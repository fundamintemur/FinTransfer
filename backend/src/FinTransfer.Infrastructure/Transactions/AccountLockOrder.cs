namespace FinTransfer.Infrastructure.Transactions;

public static class AccountLockOrder
{
    public static IReadOnlyList<Guid> Ascending(params Guid[] accountIds)
    {
        return accountIds.Distinct().OrderBy(id => id).ToArray();
    }
}
