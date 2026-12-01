using FinTransfer.Domain;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Domain.Exceptions;

namespace FinTransfer.UnitTests;

public class TransactionLedgerTests
{
    [Fact]
    public void Transfer_of_500_moves_only_the_two_customer_accounts()
    {
        var (_, cash) = LedgerSamples.OpenCash();
        var ayse = LedgerSamples.Person("Ayşe", "Yılmaz", "ayse@example.com");
        var berk = LedgerSamples.Person("Berk", "Demir", "berk@example.com");
        var ayseAccount = LedgerSamples.Liability(ayse, "FT-1000000001");
        var berkAccount = LedgerSamples.Liability(berk, "FT-1000000002");

        LedgerSamples.Deposit(ayse, cash, ayseAccount, 2000m, "FT-REF-DEP-2000");
        LedgerSamples.Deposit(berk, cash, berkAccount, 300m, "FT-REF-DEP-300");

        var transfer = Transaction.Begin(
            TransactionType.Transfer,
            500m,
            ayse.Id,
            "3f1c0b1e-6a0d-4f0a-9c1e-1b2c3d4e5f60",
            LedgerSamples.RequestHash,
            ayseAccount.Id,
            berkAccount.Id,
            "FT-20261130-0500",
            LedgerSamples.Now);

        transfer.Post(
        [
            new(ayseAccount, EntryDirection.Debit, 500m),
            new(berkAccount, EntryDirection.Credit, 500m),
        ]);

        Assert.Equal(TransactionStatus.Succeeded, transfer.Status);
        Assert.Equal(1500m, ayseAccount.Balance);
        Assert.Equal(800m, berkAccount.Balance);
        Assert.Equal(2300m, cash.Balance);

        var entries = transfer.Entries.OrderBy(entry => entry.LineNumber).ToArray();
        Assert.Equal(2, entries.Length);
        Assert.Equal(EntryDirection.Debit, entries[0].Direction);
        Assert.Equal(ayseAccount.Id, entries[0].AccountId);
        Assert.Equal(500m, entries[0].Amount);
        Assert.Equal(EntryDirection.Credit, entries[1].Direction);
        Assert.Equal(berkAccount.Id, entries[1].AccountId);
        Assert.Equal(entries.Where(entry => entry.Direction == EntryDirection.Debit).Sum(entry => entry.Amount),
            entries.Where(entry => entry.Direction == EntryDirection.Credit).Sum(entry => entry.Amount));
    }

    [Fact]
    public void Insufficient_balance_leaves_every_balance_unchanged()
    {
        var (_, cash) = LedgerSamples.OpenCash();
        var ayse = LedgerSamples.Person("Ayşe", "Yılmaz", "ayse@example.com");
        var berk = LedgerSamples.Person("Berk", "Demir", "berk@example.com");
        var ayseAccount = LedgerSamples.Liability(ayse, "FT-1000000001");
        var berkAccount = LedgerSamples.Liability(berk, "FT-1000000002");
        LedgerSamples.Deposit(ayse, cash, ayseAccount, 100m, "FT-REF-DEP-100");

        var transfer = Transaction.Begin(
            TransactionType.Transfer,
            500m,
            ayse.Id,
            "transfer-too-large",
            LedgerSamples.RequestHash,
            ayseAccount.Id,
            berkAccount.Id,
            "FT-REF-TOO-LARGE",
            LedgerSamples.Now);

        var exception = Assert.Throws<InsufficientBalanceException>(() => transfer.Post(
        [
            new(ayseAccount, EntryDirection.Debit, 500m),
            new(berkAccount, EntryDirection.Credit, 500m),
        ]));

        Assert.Equal("insufficient_balance", exception.Code);
        Assert.Equal(100m, ayseAccount.Balance);
        Assert.Equal(0m, berkAccount.Balance);
        Assert.Equal(100m, cash.Balance);
        Assert.Empty(transfer.Entries);

        transfer.Fail("insufficient_balance", "Bakiye yetmedi.");
        Assert.Equal(TransactionStatus.Failed, transfer.Status);
        Assert.Empty(transfer.Entries);
    }

    [Fact]
    public void Zero_and_negative_amounts_are_rejected_before_a_ledger_row_exists()
    {
        var zero = Assert.Throws<InvalidAmountException>(() => Transaction.Begin(
            TransactionType.Deposit,
            0m,
            Guid.NewGuid(),
            "key-zero",
            LedgerSamples.RequestHash,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "FT-REF-ZERO",
            LedgerSamples.Now));
        Assert.Equal("amount_not_positive", zero.Code);

        Assert.Throws<InvalidAmountException>(() => MoneyRules.EnsurePositive(-10m));
        Assert.Throws<AmountScaleException>(() => MoneyRules.EnsurePositive(10.001m));
    }

    [Fact]
    public void Same_idempotency_key_matches_only_the_same_request_hash()
    {
        var source = Guid.NewGuid();
        var destination = Guid.NewGuid();
        var transaction = Transaction.Begin(
            TransactionType.Transfer,
            25m,
            Guid.NewGuid(),
            "same-key",
            LedgerSamples.RequestHash,
            source,
            destination,
            "FT-REF-HASH",
            LedgerSamples.Now);

        Assert.True(transaction.MatchesRequest(LedgerSamples.RequestHash.ToUpperInvariant()));

        var otherHash = new string('b', 64);
        Assert.False(transaction.MatchesRequest(otherHash));
    }

    [Fact]
    public void Withdraw_that_would_overdraw_cash_does_not_change_the_customer_balance()
    {
        var (_, cash) = LedgerSamples.OpenCash();
        var ayse = LedgerSamples.Person("Ayşe", "Yılmaz", "ayse@example.com");
        var account = LedgerSamples.Liability(ayse, "FT-1000000001");
        LedgerSamples.Deposit(ayse, cash, account, 50m, "FT-REF-DEP-50");

        var otherCash = Account.Open(cash.CustomerId, "FT-CASH000002", "Kasa 2", AccountType.SystemCash, LedgerSamples.Now);
        var withdraw = Transaction.Begin(
            TransactionType.Withdraw,
            50m,
            ayse.Id,
            "withdraw-empty-cash",
            LedgerSamples.RequestHash,
            account.Id,
            otherCash.Id,
            "FT-REF-WITHDRAW",
            LedgerSamples.Now);

        Assert.Throws<InsufficientBalanceException>(() => withdraw.Post(
        [
            new(account, EntryDirection.Debit, 50m),
            new(otherCash, EntryDirection.Credit, 50m),
        ]));

        Assert.Equal(50m, account.Balance);
        Assert.Equal(50m, cash.Balance);
        Assert.Equal(0m, otherCash.Balance);
        Assert.Empty(withdraw.Entries);
    }
}
