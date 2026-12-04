using System.Net;
using System.Net.Http.Json;
using FinTransfer.API.Data;
using FinTransfer.API.DTOs;
using FinTransfer.API.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FinTransfer.Tests.Integration;

public class ApiTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Protected_endpoints_require_a_token() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/accounts")).StatusCode);

    [Fact]
    public async Task Duplicate_registration_and_wrong_password_are_rejected()
    {
        var client = api.CreateClient();
        var body = new { firstName = "A", lastName = "B", email = $"{Guid.NewGuid():N}@test.local", password = "Parola123!" };
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/auth/register", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/auth/register", body)).StatusCode);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { body.email, password = "Yanlis123!" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Deposit_and_withdraw_update_balance()
    {
        var client = await api.CustomerClientAsync();
        var account = await client.OpenAccountAsync();
        await client.FundAsync(account.Id, 100.50m);

        var response = await client.MoneyAsync("withdraw", new { accountId = account.Id, amount = 40.25m });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(60.25m, await client.BalanceAsync(account.Id));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-10")]
    [InlineData("1.001")]
    public async Task Invalid_amounts_are_rejected(string amount)
    {
        var client = await api.CustomerClientAsync();
        var account = await client.OpenAccountAsync();
        var response = await client.MoneyAsync("deposit",
            new { accountId = account.Id, amount = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture) });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Insufficient_funds_is_recorded_as_failed_with_reason()
    {
        var client = await api.CustomerClientAsync();
        var account = await client.OpenAccountAsync();

        var response = await client.MoneyAsync("withdraw", new { accountId = account.Id, amount = 1m });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var transaction = await response.ReadAsync<TransactionResponse>();
        Assert.Equal(TransactionStatus.Failed, transaction.Status);
        Assert.Equal("Yetersiz bakiye.", transaction.FailureReason);
        Assert.Empty(transaction.Entries);
    }

    [Fact]
    public async Task Transfer_moves_money_and_hides_the_other_sides_balance()
    {
        var alice = await api.CustomerClientAsync();
        var bob = await api.CustomerClientAsync();
        var aliceAccount = await alice.OpenAccountAsync();
        var bobAccount = await bob.OpenAccountAsync();
        await alice.FundAsync(aliceAccount.Id, 100);

        var response = await alice.MoneyAsync("transfer",
            new { sourceAccountId = aliceAccount.Id, destinationAccountNumber = bobAccount.AccountNumber, amount = 30 });

        var transaction = await response.ReadAsync<TransactionResponse>();
        Assert.Equal(aliceAccount.Id, Assert.Single(transaction.Entries).AccountId);
        Assert.Equal(70m, await alice.BalanceAsync(aliceAccount.Id));
        Assert.Equal(30m, await bob.BalanceAsync(bobAccount.Id));
        var seenByBob = await bob.GetAsync<TransactionResponse>($"/api/transactions/{transaction.Id}", true);
        Assert.Equal(bobAccount.Id, Assert.Single(seenByBob.Entries).AccountId);
    }

    [Theory]
    [InlineData("TRY", true)]  // aynı hesaba
    [InlineData("USD", false)] // farklı para birimi
    public async Task Forbidden_transfers_leave_balances_unchanged(string targetCurrency, bool sameAccount)
    {
        var client = await api.CustomerClientAsync();
        var source = await client.OpenAccountAsync();
        var target = sameAccount ? source : await client.OpenAccountAsync(targetCurrency);
        await client.FundAsync(source.Id, 50);

        var response = await client.MoneyAsync("transfer",
            new { sourceAccountId = source.Id, destinationAccountNumber = target.AccountNumber, amount = 10 });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(50m, await client.BalanceAsync(source.Id));
        if (!sameAccount) Assert.Equal(0m, await client.BalanceAsync(target.Id));
    }

    [Fact]
    public async Task Concurrent_requests_with_same_key_create_one_transaction()
    {
        var client = await api.CustomerClientAsync();
        var account = await client.OpenAccountAsync();
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => client.MoneyAsync("deposit", new { accountId = account.Id, amount = 25 }, key)));

        Assert.All(responses, response => Assert.True(response.IsSuccessStatusCode));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        var ids = new List<Guid>();
        foreach (var response in responses) ids.Add((await response.ReadAsync<TransactionResponse>()).Id);
        Assert.Single(ids.Distinct());
        Assert.Equal(25m, await client.BalanceAsync(account.Id));
    }

    [Fact]
    public async Task Reusing_a_key_with_a_different_request_is_a_conflict()
    {
        var client = await api.CustomerClientAsync();
        var account = await client.OpenAccountAsync();
        var key = Guid.NewGuid().ToString();
        await client.MoneyAsync("deposit", new { accountId = account.Id, amount = 10 }, key);

        var response = await client.MoneyAsync("deposit", new { accountId = account.Id, amount = 11 }, key);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Concurrent_withdrawals_cannot_overdraw()
    {
        var client = await api.CustomerClientAsync();
        var account = await client.OpenAccountAsync();
        await client.FundAsync(account.Id, 100);

        var responses = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => client.MoneyAsync("withdraw", new { accountId = account.Id, amount = 10 })));

        Assert.Equal(10, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
        Assert.Equal(10, responses.Count(response => response.StatusCode == HttpStatusCode.UnprocessableEntity));
        Assert.Equal(0m, await client.BalanceAsync(account.Id));
    }

    [Fact]
    public async Task Opposite_transfers_do_not_deadlock_and_preserve_total()
    {
        var client = await api.CustomerClientAsync();
        var accountA = await client.OpenAccountAsync();
        var accountB = await client.OpenAccountAsync();
        await client.FundAsync(accountA.Id, 500);
        await client.FundAsync(accountB.Id, 500);

        var responses = await Task.WhenAll(Enumerable.Range(0, 30).Select(i => client.MoneyAsync("transfer", new
        {
            sourceAccountId = i % 2 == 0 ? accountA.Id : accountB.Id,
            destinationAccountNumber = i % 2 == 0 ? accountB.AccountNumber : accountA.AccountNumber,
            amount = 5
        })));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        Assert.Equal(1000m, await client.BalanceAsync(accountA.Id) + await client.BalanceAsync(accountB.Id));
    }

    [Fact]
    public async Task Customers_cannot_access_each_others_data()
    {
        var owner = await api.CustomerClientAsync();
        var intruder = await api.CustomerClientAsync();
        var account = await owner.OpenAccountAsync();

        foreach (var url in new[]
        {
            $"/api/accounts/{account.Id}", $"/api/accounts/{account.Id}/balance",
            $"/api/customers/{account.CustomerId}", $"/api/customers/{account.CustomerId}/accounts",
            $"/api/reports/accounts/{account.Id}"
        })
            Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync(url)).StatusCode);

        var withdraw = await intruder.MoneyAsync("withdraw", new { accountId = account.Id, amount = 1 });
        Assert.Equal(HttpStatusCode.NotFound, withdraw.StatusCode);
    }

    [Fact]
    public async Task Only_admin_can_deactivate_and_inactive_account_rejects_money()
    {
        var client = await api.CustomerClientAsync();
        var admin = await api.AdminClientAsync();
        var account = await client.OpenAccountAsync();
        var url = $"/api/accounts/{account.Id}/status";

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PatchAsJsonAsync(url, new { isActive = false })).StatusCode);
        (await admin.PatchAsJsonAsync(url, new { isActive = false })).EnsureSuccessStatusCode();

        var response = await client.MoneyAsync("deposit", new { accountId = account.Id, amount = 5 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task History_supports_filter_sort_and_pagination()
    {
        var client = await api.CustomerClientAsync();
        var account = await client.OpenAccountAsync();
        foreach (var amount in new[] { 30, 10, 20 }) await client.FundAsync(account.Id, amount);
        await client.MoneyAsync("withdraw", new { accountId = account.Id, amount = 999 });
        var from = Uri.EscapeDataString(DateTimeOffset.Now.AddHours(-1).ToString("O"));

        var page = await client.GetAsync<PagedResponse<TransactionResponse>>(
            $"/api/transactions?type=Deposit&status=Completed&from={from}&sortBy=amount&sortDirection=asc&pageSize=2", true);

        Assert.Equal(3, page.TotalCount);
        Assert.Equal(new[] { 10m, 20m }, page.Items.Select(t => t.Amount));
    }

    [Fact]
    public async Task History_filters_by_min_and_max_amount()
    {
        var client = await api.CustomerClientAsync();
        var account = await client.OpenAccountAsync();
        foreach (var amount in new[] { 10m, 25m, 50m, 100m })
            await client.FundAsync(account.Id, amount);

        var minOnly = await client.GetAsync<PagedResponse<TransactionResponse>>(
            "/api/transactions?minAmount=50&sortBy=amount&sortDirection=asc", true);
        Assert.Equal(new[] { 50m, 100m }, minOnly.Items.Select(t => t.Amount));

        var maxOnly = await client.GetAsync<PagedResponse<TransactionResponse>>(
            "/api/transactions?maxAmount=25&sortBy=amount&sortDirection=asc", true);
        Assert.Equal(new[] { 10m, 25m }, maxOnly.Items.Select(t => t.Amount));

        var both = await client.GetAsync<PagedResponse<TransactionResponse>>(
            "/api/transactions?minAmount=25&maxAmount=50&sortBy=amount&sortDirection=asc", true);
        Assert.Equal(new[] { 25m, 50m }, both.Items.Select(t => t.Amount));
    }

    [Fact]
    public async Task History_rejects_invalid_amount_range()
    {
        var client = await api.CustomerClientAsync();

        var inverted = await client.GetAsync("/api/transactions?minAmount=100&maxAmount=10");
        Assert.Equal(HttpStatusCode.BadRequest, inverted.StatusCode);
        var invertedBody = await inverted.ReadAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.Contains("büyük olamaz", invertedBody.Title, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/transactions?minAmount=-1")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/transactions?maxAmount=-5")).StatusCode);
    }

    [Theory]
    [InlineData("daily")]
    [InlineData("weekly")]
    [InlineData("monthly")]
    public async Task Period_report_does_not_double_count_own_transfers(string period)
    {
        var client = await api.CustomerClientAsync();
        var accountA = await client.OpenAccountAsync();
        var accountB = await client.OpenAccountAsync();
        await client.FundAsync(accountA.Id, 100);
        await client.MoneyAsync("transfer",
            new { sourceAccountId = accountA.Id, destinationAccountNumber = accountB.AccountNumber, amount = 40 });

        var report = await client.GetAsync<PeriodReportResponse>($"/api/reports/{period}", true);

        var totals = Assert.Single(report.Summary.Totals);
        Assert.Equal((100m, 0m, 40m), (totals.TotalInflow, totals.TotalOutflow, totals.InternalTransferVolume));
    }

    [Fact]
    public async Task Financial_records_cannot_be_changed_even_with_sql()
    {
        var client = await api.CustomerClientAsync();
        var account = await client.OpenAccountAsync();
        await client.FundAsync(account.Id, 10);
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        foreach (var sql in new[]
        {
            "UPDATE \"Transactions\" SET \"Amount\" = 1", "DELETE FROM \"Transactions\"",
            "UPDATE \"TransactionEntries\" SET \"Amount\" = 1", "TRUNCATE \"TransactionEntries\""
        })
            await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(sql));
    }

    [Fact]
    public async Task Database_error_rolls_back_the_whole_transfer()
    {
        var client = await api.CustomerClientAsync();
        var accountA = await client.OpenAccountAsync();
        var accountB = await client.OpenAccountAsync();
        await client.FundAsync(accountA.Id, 100);
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Yalnızca bu testin alıcı hesabına alacak satırı yazılırken hata üretir.
        var trigger = $"""
            CREATE FUNCTION test_fail() RETURNS trigger LANGUAGE plpgsql AS $f$
            BEGIN
              IF NEW."AccountId" = '{accountB.Id}' THEN RAISE EXCEPTION 'test'; END IF;
              RETURN NEW;
            END $f$;
            CREATE TRIGGER "TR_TestFail" BEFORE INSERT ON "TransactionEntries"
              FOR EACH ROW EXECUTE FUNCTION test_fail();
            """;
        await db.Database.ExecuteSqlRawAsync(trigger);
        try
        {
            var response = await client.MoneyAsync("transfer",
                new { sourceAccountId = accountA.Id, destinationAccountNumber = accountB.AccountNumber, amount = 50 });

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Equal(100m, await client.BalanceAsync(accountA.Id));
            Assert.Equal(0m, await client.BalanceAsync(accountB.Id));
            var failed = await client.GetAsync<PagedResponse<TransactionResponse>>(
                $"/api/transactions?status=Failed&accountId={accountA.Id}", true);
            Assert.StartsWith("Sistem hatası", Assert.Single(failed.Items).FailureReason);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER \"TR_TestFail\" ON \"TransactionEntries\"; DROP FUNCTION test_fail();");
        }
    }
}
