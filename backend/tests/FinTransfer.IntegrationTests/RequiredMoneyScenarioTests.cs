using System.Net;
using System.Net.Http.Json;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.Transactions;

namespace FinTransfer.IntegrationTests;

public class RequiredMoneyScenarioTests : IClassFixture<AuthApiFactory>
{
    private readonly AuthApiFactory _factory;

    public RequiredMoneyScenarioTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact(DisplayName = "Entegrasyon: başarılı para yatırma")]
    public async Task Successful_deposit_credits_the_account()
    {
        var customer = await LedgerApi.OpenCustomerAsync(_factory, "Ayşe", "Yatır");
        var deposited = await LedgerApi.SendAsync(customer.Client, "/api/transactions/deposit", new
        {
            accountId = customer.AccountId,
            amount = "100.50",
        }, "scenario-deposit");

        Assert.Equal(HttpStatusCode.OK, deposited.Status);
        Assert.Equal("Succeeded", deposited.Body.GetProperty("status").GetString());
        Assert.Equal("100.50", await LedgerApi.BalanceAsync(customer));
        LedgerApi.AssertDoubleEntry(deposited.Body, 100.50m);
    }

    [Fact(DisplayName = "Entegrasyon: başarılı para çekme")]
    public async Task Successful_withdraw_debits_the_account()
    {
        var customer = await LedgerApi.OpenCustomerAsync(_factory, "Berk", "Çeker");
        await LedgerApi.SendAsync(customer.Client, "/api/transactions/deposit", new
        {
            accountId = customer.AccountId,
            amount = "80.00",
        }, "scenario-withdraw-seed");

        var withdrawn = await LedgerApi.SendAsync(customer.Client, "/api/transactions/withdraw", new
        {
            accountId = customer.AccountId,
            amount = "30.25",
        }, "scenario-withdraw");

        Assert.Equal(HttpStatusCode.OK, withdrawn.Status);
        Assert.Equal("Succeeded", withdrawn.Body.GetProperty("status").GetString());
        Assert.Equal("49.75", await LedgerApi.BalanceAsync(customer));
        LedgerApi.AssertDoubleEntry(withdrawn.Body, 30.25m);
    }

    [Fact(DisplayName = "Entegrasyon: başarılı para transferi")]
    public async Task Successful_transfer_updates_both_balances_and_balances_the_entries()
    {
        var source = await LedgerApi.OpenCustomerAsync(_factory, "Cem", "Gönderir");
        var destination = await LedgerApi.OpenCustomerAsync(_factory, "Deniz", "Alır");
        await LedgerApi.SendAsync(source.Client, "/api/transactions/deposit", new
        {
            accountId = source.AccountId,
            amount = "200.00",
        }, "scenario-transfer-seed");

        var transferred = await LedgerApi.SendAsync(source.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = destination.AccountNumber,
            amount = "75.00",
        }, "scenario-transfer");

        Assert.Equal(HttpStatusCode.OK, transferred.Status);
        Assert.Equal("Succeeded", transferred.Body.GetProperty("status").GetString());
        Assert.Equal("125.00", await LedgerApi.BalanceAsync(source));
        Assert.Equal("75.00", await LedgerApi.BalanceAsync(destination));
        LedgerApi.AssertDoubleEntry(transferred.Body, 75.00m);
    }

    [Fact(DisplayName = "Entegrasyon: yetersiz bakiye ile çekme")]
    public async Task Withdraw_with_insufficient_balance_fails_without_changing_the_balance()
    {
        var customer = await LedgerApi.OpenCustomerAsync(_factory, "Ece", "Çekemez");
        await LedgerApi.SendAsync(customer.Client, "/api/transactions/deposit", new
        {
            accountId = customer.AccountId,
            amount = "20.00",
        }, "scenario-poor-withdraw-seed");

        var rejected = await LedgerApi.SendAsync(customer.Client, "/api/transactions/withdraw", new
        {
            accountId = customer.AccountId,
            amount = "20.01",
        }, "scenario-poor-withdraw");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.Status);
        Assert.Contains("insufficient_balance", rejected.Raw, StringComparison.Ordinal);
        Assert.Equal("20.00", await LedgerApi.BalanceAsync(customer));
        Assert.Equal(TransactionStatus.Failed, await LedgerApi.StatusOfKeyAsync(_factory, customer.CustomerId, "scenario-poor-withdraw"));
        var failedId = await LedgerApi.IdOfKeyAsync(_factory, customer.CustomerId, "scenario-poor-withdraw");
        var detail = await LedgerApi.ReadAsync(await customer.Client.GetAsync($"/api/transactions/{failedId}"));
        Assert.Equal("Failed", detail.GetProperty("status").GetString());
        Assert.Equal(0, detail.GetProperty("entries").GetArrayLength());
    }

    [Fact(DisplayName = "Entegrasyon: yetersiz bakiye ile transfer")]
    public async Task Transfer_with_insufficient_balance_fails_without_changing_either_balance()
    {
        var source = await LedgerApi.OpenCustomerAsync(_factory, "Fikret", "Yetmez");
        var destination = await LedgerApi.OpenCustomerAsync(_factory, "Gül", "Bekler");
        await LedgerApi.SendAsync(source.Client, "/api/transactions/deposit", new
        {
            accountId = source.AccountId,
            amount = "15.00",
        }, "scenario-poor-transfer-seed");

        var rejected = await LedgerApi.SendAsync(source.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountId = destination.AccountId,
            amount = "15.01",
        }, "scenario-poor-transfer");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.Status);
        Assert.Contains("insufficient_balance", rejected.Raw, StringComparison.Ordinal);
        Assert.Equal("15.00", await LedgerApi.BalanceAsync(source));
        Assert.Equal("0.00", await LedgerApi.BalanceAsync(destination));
        Assert.Equal(TransactionStatus.Failed, await LedgerApi.StatusOfKeyAsync(_factory, source.CustomerId, "scenario-poor-transfer"));
    }

    [Fact(DisplayName = "Entegrasyon: pasif hesaba yatırma")]
    public async Task Deposit_to_a_passive_account_is_rejected()
    {
        var customer = await SeedAsync("Hale", "Pasif", "40.00");
        await MakePassiveAsync(customer);

        var rejected = await LedgerApi.SendAsync(customer.Client, "/api/transactions/deposit", new
        {
            accountId = customer.AccountId,
            amount = "10.00",
        }, "scenario-passive-deposit");

        Assert.Equal(HttpStatusCode.Conflict, rejected.Status);
        Assert.Contains("account_not_active", rejected.Raw, StringComparison.Ordinal);
        Assert.Equal("40.00", await LedgerApi.BalanceAsync(customer));
    }

    [Fact(DisplayName = "Entegrasyon: pasif hesaptan çekme")]
    public async Task Withdraw_from_a_passive_account_is_rejected()
    {
        var customer = await SeedAsync("Işık", "Pasif", "40.00");
        await MakePassiveAsync(customer);

        var rejected = await LedgerApi.SendAsync(customer.Client, "/api/transactions/withdraw", new
        {
            accountId = customer.AccountId,
            amount = "10.00",
        }, "scenario-passive-withdraw");

        Assert.Equal(HttpStatusCode.Conflict, rejected.Status);
        Assert.Contains("account_not_active", rejected.Raw, StringComparison.Ordinal);
        Assert.Equal("40.00", await LedgerApi.BalanceAsync(customer));
    }

    [Fact(DisplayName = "Entegrasyon: pasif hesaptan transfer")]
    public async Task Transfer_from_a_passive_account_is_rejected()
    {
        var source = await SeedAsync("Jale", "Pasif", "40.00");
        var destination = await LedgerApi.OpenCustomerAsync(_factory, "Kaan", "Aktif");
        await MakePassiveAsync(source);

        var rejected = await LedgerApi.SendAsync(source.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = destination.AccountNumber,
            amount = "10.00",
        }, "scenario-passive-source");

        Assert.Equal(HttpStatusCode.Conflict, rejected.Status);
        Assert.Contains("account_not_active", rejected.Raw, StringComparison.Ordinal);
        Assert.Equal("40.00", await LedgerApi.BalanceAsync(source));
        Assert.Equal("0.00", await LedgerApi.BalanceAsync(destination));
    }

    [Fact(DisplayName = "Entegrasyon: pasif hesaba transfer")]
    public async Task Transfer_to_a_passive_account_is_rejected()
    {
        var source = await SeedAsync("Lale", "Gönderir", "40.00");
        var destination = await LedgerApi.OpenCustomerAsync(_factory, "Mert", "Pasif");
        await MakePassiveAsync(destination);

        var rejected = await LedgerApi.SendAsync(source.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountId = destination.AccountId,
            amount = "10.00",
        }, "scenario-passive-destination");

        Assert.Equal(HttpStatusCode.Conflict, rejected.Status);
        Assert.Contains("account_not_active", rejected.Raw, StringComparison.Ordinal);
        Assert.Equal("40.00", await LedgerApi.BalanceAsync(source));
        Assert.Equal("0.00", await LedgerApi.BalanceAsync(destination));
    }

    [Fact(DisplayName = "Entegrasyon: negatif, sıfır ve üç kuruş")]
    public async Task Zero_negative_and_three_decimal_amounts_are_rejected()
    {
        var customer = await SeedAsync("Nur", "Tutar", "50.00");
        var other = await LedgerApi.OpenCustomerAsync(_factory, "Okan", "Hedef");
        foreach (var amount in new[] { "0", "-5.00", "10.001" })
        {
            var deposit = await LedgerApi.SendAsync(customer.Client, "/api/transactions/deposit", new
            {
                accountId = customer.AccountId,
                amount,
            }, $"bad-deposit-{amount}");
            var withdraw = await LedgerApi.SendAsync(customer.Client, "/api/transactions/withdraw", new
            {
                accountId = customer.AccountId,
                amount,
            }, $"bad-withdraw-{amount}");
            var transfer = await LedgerApi.SendAsync(customer.Client, "/api/transactions/transfer", new
            {
                sourceAccountId = customer.AccountId,
                destinationAccountNumber = other.AccountNumber,
                amount,
            }, $"bad-transfer-{amount}");

            Assert.Equal(HttpStatusCode.BadRequest, deposit.Status);
            Assert.Equal(HttpStatusCode.BadRequest, withdraw.Status);
            Assert.Equal(HttpStatusCode.BadRequest, transfer.Status);
            Assert.Contains("validation_error", deposit.Raw, StringComparison.Ordinal);
            Assert.Null(await LedgerApi.StatusOfKeyAsync(_factory, customer.CustomerId, $"bad-deposit-{amount}"));
        }

        Assert.Equal("50.00", await LedgerApi.BalanceAsync(customer));
        Assert.Equal("0.00", await LedgerApi.BalanceAsync(other));
    }

    [Fact(DisplayName = "Entegrasyon: aynı transferin tekrar gönderilmesi")]
    public async Task Replaying_the_same_transfer_returns_the_original_result()
    {
        var source = await SeedAsync("Pelin", "Tekrar", "100.00");
        var destination = await LedgerApi.OpenCustomerAsync(_factory, "Rıza", "Alır");
        var body = new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = destination.AccountNumber,
            amount = "15.00",
        };

        var first = await LedgerApi.SendAsync(source.Client, "/api/transactions/transfer", body, "scenario-replay");
        var second = await LedgerApi.SendAsync(source.Client, "/api/transactions/transfer", body, "scenario-replay");

        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal(HttpStatusCode.OK, second.Status);
        Assert.Equal(first.Body.GetProperty("id").GetGuid(), second.Body.GetProperty("id").GetGuid());
        Assert.Equal(first.Body.GetProperty("referenceNumber").GetString(), second.Body.GetProperty("referenceNumber").GetString());
        Assert.Equal("85.00", await LedgerApi.BalanceAsync(source));
        Assert.Equal("15.00", await LedgerApi.BalanceAsync(destination));
    }

    [Fact(DisplayName = "Entegrasyon: aynı anahtar, farklı gövde")]
    public async Task Same_key_with_a_different_amount_returns_409()
    {
        var source = await SeedAsync("Selin", "Çakış", "100.00");
        var destination = await LedgerApi.OpenCustomerAsync(_factory, "Tarık", "Hedef");
        var first = await LedgerApi.SendAsync(source.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = destination.AccountNumber,
            amount = "15.00",
        }, "scenario-conflict");
        Assert.Equal(HttpStatusCode.OK, first.Status);

        var conflict = await LedgerApi.SendAsync(source.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = destination.AccountNumber,
            amount = "20.00",
        }, "scenario-conflict");

        Assert.Equal(HttpStatusCode.Conflict, conflict.Status);
        Assert.Contains("idempotency_conflict", conflict.Raw, StringComparison.Ordinal);
        Assert.Equal("85.00", await LedgerApi.BalanceAsync(source));
        Assert.Equal("15.00", await LedgerApi.BalanceAsync(destination));
    }

    [Fact(DisplayName = "Entegrasyon: transfer sırasında hata oluşması")]
    public async Task Failure_during_transfer_rolls_back_both_balances()
    {
        var source = await SeedAsync("Umut", "Kesilir", "100.00");
        var destination = await LedgerApi.OpenCustomerAsync(_factory, "Veli", "Bekler");
        const string key = "scenario-mid-fail";
        LedgerDiagnostics.Arm(key);
        try
        {
            var failed = await LedgerApi.SendAsync(source.Client, "/api/transactions/transfer", new
            {
                sourceAccountId = source.AccountId,
                destinationAccountId = destination.AccountId,
                amount = "25.00",
            }, key);
            Assert.Equal(HttpStatusCode.InternalServerError, failed.Status);
        }
        finally
        {
            LedgerDiagnostics.Disarm(key);
        }

        Assert.Equal("100.00", await LedgerApi.BalanceAsync(source));
        Assert.Equal("0.00", await LedgerApi.BalanceAsync(destination));
        Assert.Null(await LedgerApi.StatusOfKeyAsync(_factory, source.CustomerId, key));
    }

    [Fact(DisplayName = "Entegrasyon: eşzamanlı çıkışlar")]
    public async Task Parallel_outflows_from_one_account_conserve_the_balance()
    {
        var source = await SeedAsync("Yeliz", "Yarış", "100.00");
        var first = await LedgerApi.OpenCustomerAsync(_factory, "Zeki", "Bir");
        var second = await LedgerApi.OpenCustomerAsync(_factory, "Arda", "İki");

        var left = LedgerApi.SendAsync(source.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = first.AccountNumber,
            amount = "60.00",
        }, "scenario-race-left");
        var right = LedgerApi.SendAsync(LedgerApi.Clone(_factory, source), "/api/transactions/transfer", new
        {
            sourceAccountId = source.AccountId,
            destinationAccountNumber = second.AccountNumber,
            amount = "60.00",
        }, "scenario-race-right");
        var results = await Task.WhenAll(left, right);

        Assert.Contains(results, result => result.Status == HttpStatusCode.OK);
        Assert.Contains(results, result => result.Status == HttpStatusCode.UnprocessableEntity);
        Assert.Equal("40.00", await LedgerApi.BalanceAsync(source));
        var received = Parse(await LedgerApi.BalanceAsync(first)) + Parse(await LedgerApi.BalanceAsync(second));
        Assert.Equal(60m, received);
        Assert.Equal(100m, Parse(await LedgerApi.BalanceAsync(source)) + received);
    }

    [Fact(DisplayName = "Entegrasyon: karşılıklı eşzamanlı transfer")]
    public async Task Opposing_transfers_do_not_deadlock_and_conserve_both_balances()
    {
        var ayse = await SeedAsync("Ayşe", "Karşı", "100.00");
        var berk = await SeedAsync("Berk", "Karşı", "80.00");

        var aToB = LedgerApi.SendAsync(ayse.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = ayse.AccountId,
            destinationAccountId = berk.AccountId,
            amount = "40.00",
        }, "scenario-a-to-b");
        var bToA = LedgerApi.SendAsync(berk.Client, "/api/transactions/transfer", new
        {
            sourceAccountId = berk.AccountId,
            destinationAccountId = ayse.AccountId,
            amount = "25.00",
        }, "scenario-b-to-a");
        var results = await Task.WhenAll(aToB, bToA);

        Assert.All(results, result => Assert.Equal(HttpStatusCode.OK, result.Status));
        Assert.DoesNotContain(results, result => result.Raw.Contains("concurrency_conflict", StringComparison.Ordinal));
        Assert.Equal("85.00", await LedgerApi.BalanceAsync(ayse));
        Assert.Equal("95.00", await LedgerApi.BalanceAsync(berk));
        Assert.Equal(180m, Parse(await LedgerApi.BalanceAsync(ayse)) + Parse(await LedgerApi.BalanceAsync(berk)));
    }

    [Fact(DisplayName = "Entegrasyon: yetkisiz kullanıcının hesaba erişememesi")]
    public async Task Stranger_cannot_read_account_balance_status_history_or_reports()
    {
        var owner = await SeedAsync("Canan", "Sahip", "30.00");
        var deposit = await LedgerApi.SendAsync(owner.Client, "/api/transactions/deposit", new
        {
            accountId = owner.AccountId,
            amount = "1.00",
        }, "scenario-owner-visible");
        Assert.Equal(HttpStatusCode.OK, deposit.Status);
        var transactionId = deposit.Body.GetProperty("id").GetGuid();
        var stranger = await LedgerApi.OpenCustomerAsync(_factory, "Derya", "Yabancı");

        var detail = await stranger.Client.GetAsync($"/api/accounts/{owner.AccountId}");
        var detailBody = await detail.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Forbidden, detail.StatusCode);
        Assert.Contains("forbidden", detailBody, StringComparison.Ordinal);
        Assert.DoesNotContain(owner.AccountNumber, detailBody, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.Client.GetAsync($"/api/accounts/{owner.AccountId}/balance")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.Client.PatchAsJsonAsync($"/api/accounts/{owner.AccountId}/status", new { status = "Passive" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.Client.GetAsync($"/api/accounts/{owner.AccountId}/transactions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.Client.GetAsync($"/api/transactions/{transactionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.Client.GetAsync($"/api/reports/summary?accountId={owner.AccountId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.Client.GetAsync($"/api/reports/accounts?accountId={owner.AccountId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.Client.GetAsync($"/api/reports/periods?granularity=day&accountId={owner.AccountId}")).StatusCode);
        Assert.Equal("31.00", await LedgerApi.BalanceAsync(owner));
    }

    [Fact(DisplayName = "Entegrasyon: oturumsuz istek")]
    public async Task Unauthenticated_requests_are_rejected()
    {
        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/accounts")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/transactions")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/reports/summary")).StatusCode);
        var deposit = await LedgerApi.SendAsync(anonymous, "/api/transactions/deposit", new
        {
            accountId = Guid.NewGuid(),
            amount = "10.00",
        }, "scenario-anonymous");
        Assert.Equal(HttpStatusCode.Unauthorized, deposit.Status);
    }

    [Fact(DisplayName = "Entegrasyon: BackOffice para hareketi yapamaz")]
    public async Task BackOffice_cannot_deposit_withdraw_or_transfer()
    {
        var owner = await SeedAsync("Emre", "Müşteri", "30.00");
        var other = await LedgerApi.OpenCustomerAsync(_factory, "Elif", "Hedef");
        var backOffice = await LedgerApi.BackOfficeClientAsync(_factory);

        var deposit = await LedgerApi.SendAsync(backOffice, "/api/transactions/deposit", new
        {
            accountId = owner.AccountId,
            amount = "10.00",
        }, "scenario-office-deposit");
        var withdraw = await LedgerApi.SendAsync(backOffice, "/api/transactions/withdraw", new
        {
            accountId = owner.AccountId,
            amount = "10.00",
        }, "scenario-office-withdraw");
        var transfer = await LedgerApi.SendAsync(backOffice, "/api/transactions/transfer", new
        {
            sourceAccountId = owner.AccountId,
            destinationAccountNumber = other.AccountNumber,
            amount = "10.00",
        }, "scenario-office-transfer");

        Assert.Equal(HttpStatusCode.Forbidden, deposit.Status);
        Assert.Equal(HttpStatusCode.Forbidden, withdraw.Status);
        Assert.Equal(HttpStatusCode.Forbidden, transfer.Status);
        Assert.Contains("forbidden", deposit.Raw, StringComparison.Ordinal);
        Assert.Equal("30.00", await LedgerApi.BalanceAsync(owner));
        Assert.Equal("0.00", await LedgerApi.BalanceAsync(other));
    }

    private async Task<CustomerSession> SeedAsync(string firstName, string lastName, string amount)
    {
        var customer = await LedgerApi.OpenCustomerAsync(_factory, firstName, lastName);
        var seeded = await LedgerApi.SendAsync(customer.Client, "/api/transactions/deposit", new
        {
            accountId = customer.AccountId,
            amount,
        }, $"seed-{customer.AccountId:N}");
        Assert.Equal(HttpStatusCode.OK, seeded.Status);
        return customer;
    }

    private static async Task MakePassiveAsync(CustomerSession customer)
    {
        var passive = await customer.Client.PatchAsJsonAsync($"/api/accounts/{customer.AccountId}/status", new { status = "Passive" });
        Assert.Equal(HttpStatusCode.OK, passive.StatusCode);
    }

    private static decimal Parse(string amount) => decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);
}
