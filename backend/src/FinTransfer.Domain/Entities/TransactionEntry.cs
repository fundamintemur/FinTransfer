using FinTransfer.Domain.Enums;

namespace FinTransfer.Domain.Entities;

public sealed class TransactionEntry
{
    private TransactionEntry()
    {
    }

    public Guid Id { get; private set; }

    public Guid TransactionId { get; private set; }

    public Guid AccountId { get; private set; }

    public EntryDirection Direction { get; private set; }

    public decimal Amount { get; private set; }

    public int LineNumber { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    internal static TransactionEntry Create(
        Guid transactionId,
        Guid accountId,
        EntryDirection direction,
        decimal amount,
        int lineNumber,
        DateTimeOffset createdAt)
    {
        MoneyRules.EnsurePositive(amount);

        return new TransactionEntry
        {
            Id = Guid.NewGuid(),
            TransactionId = transactionId,
            AccountId = accountId,
            Direction = direction,
            Amount = amount,
            LineNumber = lineNumber,
            CreatedAt = createdAt,
        };
    }
}
