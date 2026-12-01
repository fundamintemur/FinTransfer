using FinTransfer.Application.Transactions;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Domain.Exceptions;

namespace FinTransfer.UnitTests;

public class MoneyMovementRuleTests
{
    [Fact(DisplayName = "Birim: başarılı para yatırma")]
    public void Successful_deposit_debits_cash_and_credits_the_customer_for_the_same_amount()
    {
        var (_, cash) = LedgerSamples.OpenCash();
        var customer = LedgerSamples.Person("Ayşe", "Yılmaz", "ayse-deposit@example.com");
        var account = LedgerSamples.Liability(customer, "FT-1000000001");

        var deposit = LedgerSamples.Deposit(customer, cash, account, 100.50m, "FT-REF-DEP");

        Assert.Equal(TransactionStatus.Succeeded, deposit.Status);
        Assert.Equal(100.50m, account.Balance);
        Assert.Equal(100.50m, cash.Balance);
        AssertDebitEqualsCredit(deposit, 100.50m);
    }

    [Fact(DisplayName = "Birim: başarılı para çekme")]
    public void Successful_withdraw_debits_the_customer_and_credits_cash_for_the_same_amount()
    {
        var (_, cash) = LedgerSamples.OpenCash();
        var customer = LedgerSamples.Person("Ayşe", "Yılmaz", "ayse-withdraw@example.com");
        var account = LedgerSamples.Liability(customer, "FT-1000000001");
        LedgerSamples.Deposit(customer, cash, account, 100m, "FT-REF-SEED");

        var withdraw = Transaction.Begin(
            TransactionType.Withdraw,
            40.50m,
            customer.Id,
            "withdraw-40",
            LedgerSamples.RequestHash,
            account.Id,
            cash.Id,
            "FT-REF-WITHDRAW",
            LedgerSamples.Now);
        withdraw.Post(
        [
            new(account, EntryDirection.Debit, 40.50m),
            new(cash, EntryDirection.Credit, 40.50m),
        ]);

        Assert.Equal(TransactionStatus.Succeeded, withdraw.Status);
        Assert.Equal(59.50m, account.Balance);
        Assert.Equal(59.50m, cash.Balance);
        AssertDebitEqualsCredit(withdraw, 40.50m);
    }

    [Fact(DisplayName = "Birim: pasif hesaba çekme ve transfer")]
    public void Passive_account_rejects_withdraw_and_transfer_without_moving_money()
    {
        var (_, cash) = LedgerSamples.OpenCash();
        var sourceCustomer = LedgerSamples.Person("Ayşe", "Yılmaz", "ayse-passive@example.com");
        var destinationCustomer = LedgerSamples.Person("Berk", "Demir", "berk-passive@example.com");
        var source = LedgerSamples.Liability(sourceCustomer, "FT-1000000001");
        var destination = LedgerSamples.Liability(destinationCustomer, "FT-1000000002");
        LedgerSamples.Deposit(sourceCustomer, cash, source, 80m, "FT-REF-SEED");
        source.Deactivate();

        var withdraw = Begin(TransactionType.Withdraw, 10m, sourceCustomer, source.Id, cash.Id, "withdraw-passive");
        var withdrawError = Assert.Throws<AccountNotActiveException>(() => withdraw.Post(
        [
            new(source, EntryDirection.Debit, 10m),
            new(cash, EntryDirection.Credit, 10m),
        ]));
        Assert.Equal("account_not_active", withdrawError.Code);

        var outgoing = Begin(TransactionType.Transfer, 10m, sourceCustomer, source.Id, destination.Id, "transfer-from-passive");
        Assert.Throws<AccountNotActiveException>(() => outgoing.Post(
        [
            new(source, EntryDirection.Debit, 10m),
            new(destination, EntryDirection.Credit, 10m),
        ]));

        source.Activate();
        destination.Deactivate();
        var incoming = Begin(TransactionType.Transfer, 10m, sourceCustomer, source.Id, destination.Id, "transfer-to-passive");
        Assert.Throws<AccountNotActiveException>(() => incoming.Post(
        [
            new(source, EntryDirection.Debit, 10m),
            new(destination, EntryDirection.Credit, 10m),
        ]));

        Assert.Equal(80m, source.Balance);
        Assert.Equal(0m, destination.Balance);
        Assert.Equal(80m, cash.Balance);
        Assert.Empty(withdraw.Entries);
        Assert.Empty(outgoing.Entries);
        Assert.Empty(incoming.Entries);
    }

    [Fact(DisplayName = "Birim: negatif, sıfır ve üç kuruş")]
    public void Validators_reject_zero_negative_and_three_decimal_amounts()
    {
        var accountId = Guid.NewGuid();
        foreach (var amount in new[] { "0", "0.00", "-5.00", "10.001" })
        {
            Assert.False(new DepositRequestValidator().Validate(new DepositRequest(accountId, amount)).IsValid);
            Assert.False(new WithdrawRequestValidator().Validate(new WithdrawRequest(accountId, amount)).IsValid);
            Assert.False(new TransferRequestValidator().Validate(new TransferRequest(accountId, null, "FT-1000000002", amount)).IsValid);
        }

        Assert.True(new DepositRequestValidator().Validate(new DepositRequest(accountId, "10.50")).IsValid);
        Assert.True(new WithdrawRequestValidator().Validate(new WithdrawRequest(accountId, "10.50")).IsValid);
        Assert.True(new TransferRequestValidator().Validate(new TransferRequest(accountId, null, "FT-1000000002", "10.50")).IsValid);
    }

    private static Transaction Begin(
        TransactionType type,
        decimal amount,
        Customer customer,
        Guid sourceId,
        Guid destinationId,
        string key)
    {
        return Transaction.Begin(
            type,
            amount,
            customer.Id,
            key,
            LedgerSamples.RequestHash,
            sourceId,
            destinationId,
            "FT-REF-" + key,
            LedgerSamples.Now);
    }

    private static void AssertDebitEqualsCredit(Transaction transaction, decimal amount)
    {
        var debit = transaction.Entries.Where(entry => entry.Direction == EntryDirection.Debit).Sum(entry => entry.Amount);
        var credit = transaction.Entries.Where(entry => entry.Direction == EntryDirection.Credit).Sum(entry => entry.Amount);
        Assert.Equal(amount, debit);
        Assert.Equal(debit, credit);
    }
}
