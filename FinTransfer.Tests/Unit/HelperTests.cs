using System.Globalization;
using FinTransfer.API.Helpers;
using FinTransfer.API.Models;
using Xunit;

namespace FinTransfer.Tests.Unit;

public class HelperTests
{
    [Theory]
    [InlineData("0.01", true)]
    [InlineData("100.50", true)]
    [InlineData("1000000000", true)]
    [InlineData("0", false)]
    [InlineData("-5", false)]
    [InlineData("1.001", false)]
    [InlineData("1000000000.01", false)]
    public void Amount_validation(string amount, bool valid) =>
        Assert.Equal(valid, MoneyRules.ValidateAmount(decimal.Parse(amount, CultureInfo.InvariantCulture)) is null);

    private static ReportRow Row(TransactionType type, decimal amount, Guid? from, Guid? to,
        TransactionStatus status = TransactionStatus.Completed, string currency = "TRY") =>
        new(type, status, amount, currency, from, to);

    [Fact]
    public void Internal_transfer_is_not_counted_as_inflow_or_outflow()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        var summary = ReportCalculator.Calculate(
        [
            Row(TransactionType.Deposit, 100, null, a),
            Row(TransactionType.Transfer, 40, a, b),
            Row(TransactionType.Withdraw, 10, b, null),
            Row(TransactionType.Withdraw, 999, a, null, TransactionStatus.Failed)
        ], _ => true);

        var total = Assert.Single(summary.Totals);
        Assert.Equal(100m, total.TotalInflow);
        Assert.Equal(10m, total.TotalOutflow);
        Assert.Equal(90m, total.NetFlow);
        Assert.Equal(40m, total.InternalTransferVolume);
        Assert.Equal(3, summary.SuccessfulCount);
        Assert.Equal(1, summary.FailedCount);
    }

    [Fact]
    public void Transfer_crossing_scope_is_outflow_for_sender_and_inflow_for_receiver()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        ReportRow[] rows = [Row(TransactionType.Transfer, 25, a, b)];

        var sender = Assert.Single(ReportCalculator.Calculate(rows, id => id == a).Totals);
        var receiver = Assert.Single(ReportCalculator.Calculate(rows, id => id == b).Totals);

        Assert.Equal((0m, 25m), (sender.TotalInflow, sender.TotalOutflow));
        Assert.Equal((25m, 0m), (receiver.TotalInflow, receiver.TotalOutflow));
    }

    [Fact]
    public void Currencies_are_never_added_together()
    {
        var accountId = Guid.NewGuid();
        var summary = ReportCalculator.Calculate(
        [
            Row(TransactionType.Deposit, 5, null, accountId),
            Row(TransactionType.Deposit, 7, null, accountId, currency: "USD")
        ], _ => true);
        Assert.Equal(2, summary.Totals.Count);
    }

    [Fact]
    public void Weekly_period_starts_on_monday()
    {
        var period = ReportPeriod.For(PeriodKind.Weekly, new DateOnly(2026, 11, 29), TimeZoneInfo.Utc); // Pazar
        Assert.Equal(new DateOnly(2026, 11, 23), period.StartDate);
        Assert.Equal(new DateOnly(2026, 11, 29), period.EndDate);
    }

    [Fact]
    public void Monthly_period_covers_the_calendar_month()
    {
        var period = ReportPeriod.For(PeriodKind.Monthly, new DateOnly(2028, 2, 15), TimeZoneInfo.Utc);
        Assert.Equal(new DateOnly(2028, 2, 29), period.EndDate);
    }

    [Fact]
    public void Day_boundary_follows_configured_time_zone()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        var period = ReportPeriod.For(PeriodKind.Daily, new DateOnly(2026, 11, 30), zone);
        Assert.Equal(new DateTime(2026, 11, 29, 21, 0, 0, DateTimeKind.Utc), period.StartUtc);
    }

    [Fact]
    public void Request_hash_ignores_decimal_scale_but_not_amount()
    {
        var id = Guid.NewGuid();
        var hash = RequestHasher.Hash("Deposit", id, null, 10m, null);
        Assert.Equal(hash, RequestHasher.Hash("Deposit", id, null, 10.00m, null));
        Assert.NotEqual(hash, RequestHasher.Hash("Deposit", id, null, 10.01m, null));
        Assert.NotEqual(hash, RequestHasher.Hash("Withdraw", id, null, 10m, null));
    }

    [Fact]
    public void Generated_numbers_have_expected_format()
    {
        Assert.Matches(@"^\d{16}$", NumberGenerator.AccountNumber());
        Assert.Matches(@"^TXN-20261130-[0-9A-F]{16}$", NumberGenerator.TransactionReference(new DateTime(2026, 11, 30)));
    }

    [Fact]
    public void Customer_can_access_only_own_data()
    {
        var own = Guid.NewGuid();
        var user = new CurrentUser(Guid.NewGuid(), UserRole.Customer, own);
        Assert.True(user.CanAccessCustomer(own));
        Assert.False(user.CanAccessCustomer(Guid.NewGuid()));
    }
}
