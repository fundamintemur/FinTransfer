using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FinTransfer.Application.Abstractions;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.Persistence;
using FinTransfer.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinTransfer.IntegrationTests;

public class TransactionEndpointTests : IClassFixture<AuthApiFactory>
{
    private readonly AuthApiFactory _factory;

    public TransactionEndpointTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Deposit_withdraw_and_transfer_keep_a_balanced_ledger()
    {
        var source = await OpenCustomerAsync("Ayşe", "Yılmaz");
        var destination = await OpenCustomerAsync("Berk", "Demir");

        var deposited = await SendAsync(source.Client, "/api/transactions/deposit", new
        {
            accountId = source.AccountId,
            amount = "100.50",
        }, "deposit-100");
        Assert.Equal(HttpStatusCode.OK, deposited.Status);
        Assert.Equal("Succeeded", deposited.Body.GetProperty("status").GetString());
        Assert.StartsWith("FT-", deposited.Body.GetProperty("referenceNumber").GetString(), StringComparison.Ordinal);
        Assert.Equal(2, deposited.Body.GetProperty("entries").GetArrayLength());
        Assert.Equal("100.50", await BalanceAsync(source, source.AccountId));

        var withdrawn = await SendAsync(source.Client, "/api/transactions/withdraw", new
        {
            accountId = source.AccountId,
            amount = "40.50",
        }, "withdraw-40");
        Assert.Equal(HttpStatusCode.OK, withdrawn.Status);
        Assert.Equal("60.00", await BalanceAsync(source, source.AccountId));

        var transferred = await SendAsync(source.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = destination.AccountNumber,
            amount = "10.00",
        }, "transfer-10");
        Assert.Equal(HttpStatusCode.OK, transferred.Status);
        var entries = transferred.Body.GetProperty("entries").EnumerateArray().ToArray();
        Assert.Equal("Debit", entries[0].GetProperty("direction").GetString());
        Assert.Equal("Credit", entries[1].GetProperty("direction").GetString());
        Assert.Equal("50.00", await BalanceAsync(source, source.AccountId));
        Assert.Equal("10.00", await BalanceAsync(destination, destination.AccountId));

        var detail = await source.Client.GetAsync($"/api/transactions/{transferred.Body.GetProperty("id").GetGuid()}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var hidden = await destination.Client.GetAsync($"/api/transactions/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        var stranger = await OpenCustomerAsync("Cem", "Ak");
        var forbidden = await stranger.Client.GetAsync($"/api/transactions/{transferred.Body.GetProperty("id").GetGuid()}");
        var forbiddenBody = await forbidden.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.DoesNotContain("10.00", forbiddenBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Insufficient_balance_passive_account_and_bad_amounts_do_not_move_money()
    {
        var customer = await OpenCustomerAsync("Deniz", "Kaya");
        await SendAsync(customer.Client, "/api/transactions/deposit", new
        {
            accountId = customer.AccountId,
            amount = "50.00",
        }, "seed-50");

        var tooMuch = await SendAsync(customer.Client, "/api/transactions/withdraw", new
        {
            accountId = customer.AccountId,
            amount = "80.00",
        }, "withdraw-too-much");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooMuch.Status);
        Assert.Contains("insufficient_balance", tooMuch.Raw, StringComparison.Ordinal);
        Assert.Equal("50.00", await BalanceAsync(customer, customer.AccountId));
        Assert.Equal(TransactionStatus.Failed, await StatusOfKeyAsync(customer.CustomerId, "withdraw-too-much"));

        var passive = await customer.Client.PatchAsJsonAsync(
            $"/api/accounts/{customer.AccountId}/status",
            new { status = "Passive" });
        Assert.Equal(HttpStatusCode.OK, passive.StatusCode);
        var rejected = await SendAsync(customer.Client, "/api/transactions/deposit", new
        {
            accountId = customer.AccountId,
            amount = "10.00",
        }, "deposit-passive");
        Assert.Equal(HttpStatusCode.Conflict, rejected.Status);
        Assert.Contains("account_not_active", rejected.Raw, StringComparison.Ordinal);
        Assert.Equal("50.00", await BalanceAsync(customer, customer.AccountId));

        await customer.Client.PatchAsJsonAsync($"/api/accounts/{customer.AccountId}/status", new { status = "Active" });
        foreach (var amount in new[] { "0", "-5.00", "10.001" })
        {
            var bad = await SendAsync(customer.Client, "/api/transactions/deposit", new
            {
                accountId = customer.AccountId,
                amount,
            }, $"bad-{amount}");
            Assert.Equal(HttpStatusCode.BadRequest, bad.Status);
        }

        Assert.Equal("50.00", await BalanceAsync(customer, customer.AccountId));
    }

    [Fact]
    public async Task Same_idempotency_key_does_not_transfer_twice_and_a_different_body_conflicts()
    {
        var source = await OpenCustomerAsync("Ece", "Su");
        var destination = await OpenCustomerAsync("Fikret", "Tan");
        await SendAsync(source.Client, "/api/transactions/deposit", new
        {
            accountId = source.AccountId,
            amount = "100.00",
        }, "seed-ece");

        var body = new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = destination.AccountNumber,
            amount = "15.00",
        };
        var first = await SendAsync(source.Client, "/api/transactions/transfer", body, "same-key");
        var second = await SendAsync(source.Client, "/api/transactions/transfer", body, "same-key");
        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal(HttpStatusCode.OK, second.Status);
        Assert.Equal(first.Body.GetProperty("id").GetGuid(), second.Body.GetProperty("id").GetGuid());
        Assert.Equal("85.00", await BalanceAsync(source, source.AccountId));
        Assert.Equal("15.00", await BalanceAsync(destination, destination.AccountId));

        var conflict = await SendAsync(source.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = destination.AccountNumber,
            amount = "20.00",
        }, "same-key");
        Assert.Equal(HttpStatusCode.Conflict, conflict.Status);
        Assert.Contains("idempotency_conflict", conflict.Raw, StringComparison.Ordinal);
        Assert.Equal("85.00", await BalanceAsync(source, source.AccountId));
    }

    [Fact]
    public async Task Customer_cannot_spend_another_account_and_backoffice_cannot_move_money()
    {
        var owner = await OpenCustomerAsync("Gül", "Ak");
        await SendAsync(owner.Client, "/api/transactions/deposit", new
        {
            accountId = owner.AccountId,
            amount = "30.00",
        }, "seed-gul");
        var stranger = await OpenCustomerAsync("Hale", "Er");
        var stolen = await SendAsync(stranger.Client, "/api/transactions/withdraw", new
        {
            accountId = owner.AccountId,
            amount = "10.00",
        }, "stolen");
        Assert.Equal(HttpStatusCode.Forbidden, stolen.Status);
        Assert.Equal("30.00", await BalanceAsync(owner, owner.AccountId));

        var backOffice = await BackOfficeClientAsync();
        var blocked = await SendAsync(backOffice, "/api/transactions/deposit", new
        {
            accountId = owner.AccountId,
            amount = "10.00",
        }, "office-deposit");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.Status);
        Assert.Contains("forbidden", blocked.Raw, StringComparison.Ordinal);
        Assert.Equal("30.00", await BalanceAsync(owner, owner.AccountId));
    }

    [Fact]
    public async Task Failure_after_the_balance_update_rolls_the_transfer_back()
    {
        var source = await OpenCustomerAsync("Işık", "Yol");
        var destination = await OpenCustomerAsync("Jale", "Nur");
        await SendAsync(source.Client, "/api/transactions/deposit", new
        {
            accountId = source.AccountId,
            amount = "100.00",
        }, "seed-isik");

        LedgerDiagnostics.Arm("mid-fail");
        try
        {
            var failed = await SendAsync(source.Client, "/api/transactions/transfer", new
            {
                sourceAccountId = source.AccountId,
                destinationAccountId = destination.AccountId,
                amount = "25.00",
            }, "mid-fail");
            Assert.Equal(HttpStatusCode.InternalServerError, failed.Status);
        }
        finally
        {
            LedgerDiagnostics.Disarm("mid-fail");
        }

        Assert.Equal("100.00", await BalanceAsync(source, source.AccountId));
        Assert.Equal("0.00", await BalanceAsync(destination, destination.AccountId));
        Assert.Null(await StatusOfKeyAsync(source.CustomerId, "mid-fail"));
    }

    [Fact]
    public async Task Concurrent_transfers_keep_the_source_balance_exact()
    {
        var source = await OpenCustomerAsync("Kaan", "El");
        var first = await OpenCustomerAsync("Lale", "Su");
        var second = await OpenCustomerAsync("Mert", "Taş");
        await SendAsync(source.Client, "/api/transactions/deposit", new
        {
            accountId = source.AccountId,
            amount = "100.00",
        }, "seed-kaan");

        var left = SendAsync(source.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = first.AccountNumber,
            amount = "60.00",
        }, "race-left");
        var right = SendAsync(Clone(source), "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = second.AccountNumber,
            amount = "60.00",
        }, "race-right");
        var results = await Task.WhenAll(left, right);
        Assert.Contains(results, result => result.Status == HttpStatusCode.OK);
        Assert.Contains(results, result => result.Status == HttpStatusCode.UnprocessableEntity);
        Assert.Equal("40.00", await BalanceAsync(source, source.AccountId));
        var received = decimal.Parse(await BalanceAsync(first, first.AccountId), System.Globalization.CultureInfo.InvariantCulture)
            + decimal.Parse(await BalanceAsync(second, second.AccountId), System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(60m, received);
    }

    private async Task<CustomerSession> OpenCustomerAsync(string firstName, string lastName)
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        using var anonymous = _factory.CreateClient();
        var registered = await anonymous.PostAsJsonAsync("/api/auth/register", new
        {
            firstName,
            lastName,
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
            account.GetProperty("id").GetGuid(),
            account.GetProperty("accountNumber").GetString()!);
    }

    private HttpClient Clone(CustomerSession session)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = session.Client.DefaultRequestHeaders.Authorization;
        return client;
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

    private static async Task<MoneyCall> SendAsync(HttpClient client, string path, object body, string key)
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

    private static async Task<string> BalanceAsync(CustomerSession session, Guid accountId)
    {
        var body = await ReadAsync(await session.Client.GetAsync($"/api/accounts/{accountId}/balance"));
        return body.GetProperty("balance").GetString()!;
    }

    private async Task<TransactionStatus?> StatusOfKeyAsync(Guid customerId, string key)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var transaction = await database.Transactions.AsNoTracking()
            .SingleOrDefaultAsync(item => item.InitiatedByCustomerId == customerId && item.IdempotencyKey == key);
        return transaction?.Status;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, json);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private sealed record CustomerSession(HttpClient Client, Guid CustomerId, Guid AccountId, string AccountNumber);

    private readonly record struct MoneyCall(HttpStatusCode Status, JsonElement Body, string Raw);
}
