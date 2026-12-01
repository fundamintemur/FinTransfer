using FinTransfer.Domain;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.Transactions;

namespace FinTransfer.UnitTests;

public class LedgerInfrastructureTests
{
    [Fact]
    public void Account_locks_are_taken_in_ascending_id_order()
    {
        var first = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var second = Guid.Parse("00000000-0000-0000-0000-000000000001");

        var order = AccountLockOrder.Ascending(first, second, second);

        Assert.Equal([second, first], order);
    }

    [Fact]
    public void Same_money_movement_has_a_stable_request_hash()
    {
        var source = Guid.Parse("10000000-0000-0000-0000-000000000001");
        var destination = Guid.Parse("20000000-0000-0000-0000-000000000002");

        var first = RequestHasher.Compute(TransactionType.Transfer, 500m, source, destination);
        var second = RequestHasher.Compute(TransactionType.Transfer, 500.00m, source, destination);
        var differentAmount = RequestHasher.Compute(TransactionType.Transfer, 400m, source, destination);

        Assert.Equal(64, first.Length);
        Assert.Equal(first, second);
        Assert.NotEqual(first, differentAmount);
        Assert.Equal("500.00", Money.Format(500m));
    }
}
