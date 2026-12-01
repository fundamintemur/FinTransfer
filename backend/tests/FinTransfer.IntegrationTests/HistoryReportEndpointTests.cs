using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FinTransfer.Application.Abstractions;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinTransfer.IntegrationTests;

public class HistoryReportEndpointTests : IClassFixture<AuthApiFactory>
{
    private readonly AuthApiFactory _factory;

    public HistoryReportEndpointTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Filters_pagination_sorting_and_reports_stay_inside_the_callers_accounts()
    {
        var owner = await OpenCustomerAsync();
        var other = await OpenCustomerAsync();
        await PostAsync(owner.Client, "/api/transactions/deposit", new { accountId = owner.AccountId, amount = "100.00" }, "dep-100");
        await PostAsync(owner.Client, "/api/transactions/deposit", new { accountId = owner.AccountId, amount = "25.00" }, "dep-25");
        await PostAsync(owner.Client, "/api/transactions/withdraw", new { accountId = owner.AccountId, amount = "30.00" }, "wd-30");
        var failed = await PostAsync(owner.Client, "/api/transactions/withdraw", new { accountId = owner.AccountId, amount = "200.00" }, "wd-fail");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, failed.Status);
        await PostAsync(other.Client, "/api/transactions/deposit", new { accountId = other.AccountId, amount = "10.00" }, "other-dep");

        await ShiftAsync(owner.CustomerId, "dep-100", new DateTimeOffset(2026, 10, 5, 9, 0, 0, TimeSpan.Zero));
        await ShiftAsync(owner.CustomerId, "dep-25", new DateTimeOffset(2026, 10, 12, 9, 0, 0, TimeSpan.Zero));
        await ShiftAsync(owner.CustomerId, "wd-30", new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero));
        await ShiftAsync(owner.CustomerId, "wd-fail", new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero));

        var history = await GetAsync(owner.Client, $"/api/accounts/{owner.AccountId}/transactions?page=1&pageSize=20");
        Assert.Equal(4, history.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, history.GetProperty("totalPages").GetInt32());
        Assert.Equal(4, history.GetProperty("items").GetArrayLength());
        Assert.DoesNotContain(history.GetProperty("items").EnumerateArray(), item => item.GetProperty("amount").GetString() == "10.00");

        var deposits = await GetAsync(owner.Client, $"/api/accounts/{owner.AccountId}/transactions?type=Deposit");
        Assert.Equal(2, deposits.GetProperty("totalCount").GetInt32());
        Assert.All(deposits.GetProperty("items").EnumerateArray(), item => Assert.Equal("Deposit", item.GetProperty("type").GetString()));

        var failures = await GetAsync(owner.Client, "/api/transactions?status=Failed&minAmount=100.00&maxAmount=200.00");
        Assert.Equal(1, failures.GetProperty("totalCount").GetInt32());
        Assert.Equal("200.00", failures.GetProperty("items")[0].GetProperty("amount").GetString());
        Assert.Equal("insufficient_balance", failures.GetProperty("items")[0].GetProperty("failureCode").GetString());

        var november = await GetAsync(owner.Client, "/api/transactions?from=2026-11-01T00:00:00Z&to=2026-11-03T00:00:00Z");
        Assert.Equal(2, november.GetProperty("totalCount").GetInt32());

        var oldest = await GetAsync(owner.Client, "/api/transactions?sort=createdAt&direction=asc&pageSize=1");
        Assert.Equal("100.00", oldest.GetProperty("items")[0].GetProperty("amount").GetString());
        var newest = await GetAsync(owner.Client, "/api/transactions?sort=createdAt&direction=desc&pageSize=1");
        Assert.Equal("200.00", newest.GetProperty("items")[0].GetProperty("amount").GetString());
        var smallest = await GetAsync(owner.Client, "/api/transactions?sort=amount&direction=asc&page=2&pageSize=1");
        Assert.Equal(4, smallest.GetProperty("totalCount").GetInt32());
        Assert.Equal(4, smallest.GetProperty("totalPages").GetInt32());
        Assert.Equal("30.00", smallest.GetProperty("items")[0].GetProperty("amount").GetString());
        var largest = await GetAsync(owner.Client, "/api/transactions?sort=amount&direction=desc&pageSize=1");
        Assert.Equal("200.00", largest.GetProperty("items")[0].GetProperty("amount").GetString());

        var detail = await GetAsync(owner.Client, $"/api/transactions/{oldest.GetProperty("items")[0].GetProperty("id").GetGuid()}");
        Assert.StartsWith("FT-", detail.GetProperty("referenceNumber").GetString(), StringComparison.Ordinal);
        Assert.Equal("100.00", detail.GetProperty("amount").GetString());
        Assert.Equal(2, detail.GetProperty("entries").GetArrayLength());
        Assert.All(detail.GetProperty("entries").EnumerateArray(), entry => Assert.Equal("100.00", entry.GetProperty("amount").GetString()));
        var failedDetail = await GetAsync(owner.Client, $"/api/transactions/{failures.GetProperty("items")[0].GetProperty("id").GetGuid()}");
        Assert.Equal("insufficient_balance", failedDetail.GetProperty("failureCode").GetString());
        Assert.Equal(0, failedDetail.GetProperty("entries").GetArrayLength());

        var summary = await GetAsync(owner.Client, "/api/reports/summary");
        Assert.Equal("125.00", summary.GetProperty("totalInflow").GetString());
        Assert.Equal("30.00", summary.GetProperty("totalOutflow").GetString());
        Assert.Equal("95.00", summary.GetProperty("netFlow").GetString());
        Assert.Equal(3, summary.GetProperty("succeededCount").GetInt32());
        Assert.Equal("155.00", summary.GetProperty("succeededTotal").GetString());
        Assert.Equal(1, summary.GetProperty("failedCount").GetInt32());
        Assert.Equal("200.00", summary.GetProperty("failedTotal").GetString());

        var daily = await GetAsync(owner.Client, "/api/reports/periods?granularity=day");
        Assert.Equal(3, daily.GetArrayLength());
        Assert.Contains(daily.EnumerateArray(), bucket => bucket.GetProperty("totalInflow").GetString() == "100.00" && bucket.GetProperty("succeededCount").GetInt32() == 1);
        Assert.Contains(daily.EnumerateArray(), bucket => bucket.GetProperty("totalInflow").GetString() == "25.00");
        Assert.Contains(daily.EnumerateArray(), bucket => bucket.GetProperty("totalOutflow").GetString() == "30.00" && bucket.GetProperty("failedCount").GetInt32() == 1);

        var weekly = await GetAsync(owner.Client, "/api/reports/periods?granularity=week");
        Assert.Equal(3, weekly.GetArrayLength());
        var monthly = await GetAsync(owner.Client, "/api/reports/periods?granularity=month");
        Assert.Equal(2, monthly.GetArrayLength());
        Assert.Contains(monthly.EnumerateArray(), bucket => bucket.GetProperty("totalInflow").GetString() == "125.00" && bucket.GetProperty("succeededCount").GetInt32() == 2);
        Assert.Contains(monthly.EnumerateArray(), bucket => bucket.GetProperty("totalOutflow").GetString() == "30.00" && bucket.GetProperty("failedCount").GetInt32() == 1);

        var movements = await GetAsync(owner.Client, "/api/reports/accounts");
        Assert.Equal(1, movements.GetArrayLength());
        Assert.Equal(owner.AccountId, movements[0].GetProperty("accountId").GetGuid());
        Assert.Equal("125.00", movements[0].GetProperty("totalInflow").GetString());
        Assert.Equal("30.00", movements[0].GetProperty("totalOutflow").GetString());
        Assert.Equal(3, movements[0].GetProperty("succeededCount").GetInt32());
        Assert.Equal(1, movements[0].GetProperty("failedCount").GetInt32());

        var backOffice = await BackOfficeClientAsync();
        var officeSummary = await GetAsync(backOffice, $"/api/reports/summary?accountId={owner.AccountId}");
        Assert.Equal("125.00", officeSummary.GetProperty("totalInflow").GetString());
        var officeHistory = await GetAsync(backOffice, $"/api/accounts/{owner.AccountId}/transactions?pageSize=1");
        Assert.Equal(4, officeHistory.GetProperty("totalCount").GetInt32());

        var forbidden = await owner.Client.GetAsync($"/api/accounts/{other.AccountId}/transactions");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Contains("forbidden", await forbidden.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        var hiddenSummary = await owner.Client.GetAsync($"/api/reports/summary?accountId={other.AccountId}");
        Assert.Equal(HttpStatusCode.Forbidden, hiddenSummary.StatusCode);

        var cashId = await SystemCashIdAsync();
        var missing = await backOffice.GetAsync($"/api/accounts/{cashId}/transactions");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/transactions")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/reports/summary")).StatusCode);
    }

    [Fact]
    public async Task Invalid_filters_return_problem_details()
    {
        var owner = await OpenCustomerAsync();
        foreach (var path in new[]
        {
            "/api/transactions?page=0",
            "/api/transactions?pageSize=101",
            "/api/transactions?from=2026-11-03T00:00:00Z&to=2026-11-01T00:00:00Z",
            "/api/transactions?minAmount=50.00&maxAmount=10.00",
            "/api/transactions?sort=balance",
            "/api/transactions?from=not-a-date",
            "/api/reports/periods?granularity=year",
            "/api/reports/summary?from=2026-12-01T00:00:00Z&to=2026-11-01T00:00:00Z",
        })
        {
            var response = await owner.Client.GetAsync(path);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("validation_error", body, StringComparison.Ordinal);
        }
    }

    private async Task<CustomerSession> OpenCustomerAsync()
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        using var anonymous = _factory.CreateClient();
        var registered = await anonymous.PostAsJsonAsync("/api/auth/register", new
        {
            firstName = "Ayşe",
            lastName = "Yılmaz",
            email,
            password = "Test-pass-1",
        });
        var token = (await ReadAsync(registered)).GetProperty("accessToken").GetString()!;
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var account = await ReadAsync(await client.PostAsJsonAsync("/api/accounts", new { name = "Vadesiz" }));
        return new CustomerSession(
            client,
            account.GetProperty("customerId").GetGuid(),
            account.GetProperty("id").GetGuid());
    }

    private async Task<HttpClient> BackOfficeClientAsync()
    {
        var email = $"ops-{Guid.NewGuid():N}@example.com";
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        database.Customers.Add(Customer.Open("Operasyon", "Test", email, passwords.Hash("Test-pass-1"), CustomerRole.BackOffice, time.GetUtcNow()));
        await database.SaveChangesAsync();
        using var anonymous = _factory.CreateClient();
        var login = await anonymous.PostAsJsonAsync("/api/auth/login", new { email, password = "Test-pass-1" });
        var token = (await ReadAsync(login)).GetProperty("accessToken").GetString()!;
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task ShiftAsync(Guid customerId, string key, DateTimeOffset at)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE "Transactions"
            SET "CreatedAt" = {at}
            WHERE "InitiatedByCustomerId" = {customerId} AND "IdempotencyKey" = {key}
            """);
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE "TransactionEntries" AS entry
            SET "CreatedAt" = {at}
            FROM "Transactions" AS tx
            WHERE entry."TransactionId" = tx."Id"
              AND tx."InitiatedByCustomerId" = {customerId}
              AND tx."IdempotencyKey" = {key}
            """);
    }

    private async Task<Guid> SystemCashIdAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await database.Accounts.AsNoTracking()
            .Where(account => account.Type == AccountType.SystemCash)
            .Select(account => account.Id)
            .SingleAsync();
    }

    private static async Task<MoneyCall> PostAsync(HttpClient client, string path, object body, string key)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body),
        };
        message.Headers.Add("Idempotency-Key", key);
        var response = await client.SendAsync(message);
        var raw = await response.Content.ReadAsStringAsync();
        return new MoneyCall(response.StatusCode, raw);
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        return await ReadAsync(response);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, json);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private sealed record CustomerSession(HttpClient Client, Guid CustomerId, Guid AccountId);

    private readonly record struct MoneyCall(HttpStatusCode Status, string Raw);
}
