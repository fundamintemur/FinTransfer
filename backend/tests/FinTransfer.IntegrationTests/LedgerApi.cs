using System.Globalization;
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

internal static class LedgerApi
{
    public static async Task<CustomerSession> OpenCustomerAsync(AuthApiFactory factory, string firstName, string lastName)
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        using var anonymous = factory.CreateClient();
        var registered = await anonymous.PostAsJsonAsync("/api/auth/register", new
        {
            firstName,
            lastName,
            email,
            password = "Test-pass-1",
        });
        var token = (await ReadAsync(registered)).GetProperty("accessToken").GetString()!;
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var account = await ReadAsync(await client.PostAsJsonAsync("/api/accounts", new { name = "Vadesiz" }));
        return new CustomerSession(
            client,
            account.GetProperty("customerId").GetGuid(),
            account.GetProperty("id").GetGuid(),
            account.GetProperty("accountNumber").GetString()!);
    }

    public static async Task<HttpClient> BackOfficeClientAsync(AuthApiFactory factory)
    {
        var email = $"ops-{Guid.NewGuid():N}@example.com";
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        database.Customers.Add(Customer.Open("Operasyon", "Test", email, passwords.Hash("Test-pass-1"), CustomerRole.BackOffice, time.GetUtcNow()));
        await database.SaveChangesAsync();
        using var anonymous = factory.CreateClient();
        var login = await anonymous.PostAsJsonAsync("/api/auth/login", new { email, password = "Test-pass-1" });
        var token = (await ReadAsync(login)).GetProperty("accessToken").GetString()!;
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static HttpClient Clone(AuthApiFactory factory, CustomerSession session)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = session.Client.DefaultRequestHeaders.Authorization;
        return client;
    }

    public static async Task<MoneyCall> SendAsync(HttpClient client, string path, object body, string key)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body),
        };
        message.Headers.Add("Idempotency-Key", key);
        var response = await client.SendAsync(message);
        var raw = await response.Content.ReadAsStringAsync();
        JsonElement json = default;
        if (raw.StartsWith('{') || raw.StartsWith('['))
        {
            using var document = JsonDocument.Parse(raw);
            json = document.RootElement.Clone();
        }

        return new MoneyCall(response.StatusCode, json, raw);
    }

    public static async Task<string> BalanceAsync(CustomerSession session)
    {
        var body = await ReadAsync(await session.Client.GetAsync($"/api/accounts/{session.AccountId}/balance"));
        return body.GetProperty("balance").GetString()!;
    }

    public static async Task<TransactionStatus?> StatusOfKeyAsync(AuthApiFactory factory, Guid customerId, string key)
    {
        var transaction = await FindByKeyAsync(factory, customerId, key);
        return transaction?.Status;
    }

    public static async Task<Guid?> IdOfKeyAsync(AuthApiFactory factory, Guid customerId, string key)
    {
        var transaction = await FindByKeyAsync(factory, customerId, key);
        return transaction?.Id;
    }

    private static async Task<Transaction?> FindByKeyAsync(AuthApiFactory factory, Guid customerId, string key)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await database.Transactions.AsNoTracking()
            .SingleOrDefaultAsync(item => item.InitiatedByCustomerId == customerId && item.IdempotencyKey == key);
    }

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, json);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    public static void AssertDoubleEntry(JsonElement body, decimal amount)
    {
        var entries = body.GetProperty("entries").EnumerateArray().ToArray();
        var debit = entries.Where(entry => entry.GetProperty("direction").GetString() == "Debit")
            .Sum(entry => decimal.Parse(entry.GetProperty("amount").GetString()!, CultureInfo.InvariantCulture));
        var credit = entries.Where(entry => entry.GetProperty("direction").GetString() == "Credit")
            .Sum(entry => decimal.Parse(entry.GetProperty("amount").GetString()!, CultureInfo.InvariantCulture));
        Assert.Equal(amount, debit);
        Assert.Equal(debit, credit);
        Assert.StartsWith("FT-", body.GetProperty("referenceNumber").GetString(), StringComparison.Ordinal);
    }
}

internal sealed record CustomerSession(HttpClient Client, Guid CustomerId, Guid AccountId, string AccountNumber);

internal readonly record struct MoneyCall(HttpStatusCode Status, JsonElement Body, string Raw);
