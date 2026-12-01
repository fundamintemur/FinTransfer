using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;

namespace FinTransfer.UnitTests;

internal static class LedgerSamples
{
    public static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    public const string RequestHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    public static Customer Person(string firstName, string lastName, string email)
    {
        return Customer.Open(firstName, lastName, email, "pbkdf2-placeholder", CustomerRole.Customer, Now);
    }

    public static (Customer Owner, Account Cash) OpenCash()
    {
        var owner = Customer.OpenSystem(Now);
        var cash = Account.Open(owner.Id, "FT-CASH000001", "Kasa", AccountType.SystemCash, Now);
        return (owner, cash);
    }

    public static Account Liability(Customer owner, string accountNumber)
    {
        return Account.Open(owner.Id, accountNumber, "Vadesiz", AccountType.CustomerLiability, Now);
    }

    public static Transaction Deposit(Customer customer, Account cash, Account account, decimal amount, string reference)
    {
        var transaction = Transaction.Begin(
            TransactionType.Deposit,
            amount,
            customer.Id,
            $"deposit-{reference}",
            RequestHash,
            cash.Id,
            account.Id,
            reference,
            Now);

        transaction.Post(
        [
            new(cash, EntryDirection.Debit, amount),
            new(account, EntryDirection.Credit, amount),
        ]);

        return transaction;
    }
}
