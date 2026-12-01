using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Domain.Exceptions;

namespace FinTransfer.UnitTests;

public class AccountTests
{
    [Fact]
    public void Account_number_rejects_iban_and_short_values()
    {
        var owner = LedgerSamples.Person("Ada", "Test", "ada@example.com");

        var iban = Assert.Throws<DomainException>(() =>
            Account.Open(owner.Id, "TR330006100519786457841326", "Vadesiz", AccountType.CustomerLiability, LedgerSamples.Now));
        Assert.Equal("account_number_not_iban", iban.Code);

        var shortNumber = Assert.Throws<DomainException>(() =>
            Account.Open(owner.Id, "FT-123", "Vadesiz", AccountType.CustomerLiability, LedgerSamples.Now));
        Assert.Equal("account_number_invalid", shortNumber.Code);
    }

    [Fact]
    public void System_cash_cannot_be_deactivated()
    {
        var (_, cash) = LedgerSamples.OpenCash();

        var exception = Assert.Throws<DomainException>(cash.Deactivate);

        Assert.Equal("system_account_protected", exception.Code);
        Assert.Equal(AccountStatus.Active, cash.Status);
    }

    [Fact]
    public void Passive_customer_account_rejects_a_deposit_leg()
    {
        var (_, cash) = LedgerSamples.OpenCash();
        var owner = LedgerSamples.Person("Ada", "Test", "ada@example.com");
        var account = LedgerSamples.Liability(owner, "FT-1000000001");
        account.Deactivate();

        var transaction = Transaction.Begin(
            TransactionType.Deposit,
            10m,
            owner.Id,
            "deposit-passive",
            LedgerSamples.RequestHash,
            cash.Id,
            account.Id,
            "FT-REF-PASSIVE",
            LedgerSamples.Now);

        var exception = Assert.Throws<AccountNotActiveException>(() => transaction.Post(
        [
            new(cash, EntryDirection.Debit, 10m),
            new(account, EntryDirection.Credit, 10m),
        ]));

        Assert.Equal("account_not_active", exception.Code);
        Assert.Equal(0m, account.Balance);
        Assert.Equal(0m, cash.Balance);
        Assert.Empty(transaction.Entries);
        Assert.Equal(TransactionStatus.Pending, transaction.Status);
    }
}
