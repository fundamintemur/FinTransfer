using FinTransfer.Application.History;
using FinTransfer.Application.Reports;

namespace FinTransfer.UnitTests;

public class HistoryQueryValidatorTests
{
    private readonly HistoryQueryValidator _history = new();
    private readonly ReportQueryValidator _reports = new();
    private readonly PeriodQueryValidator _periods = new();

    [Fact]
    public void Rejects_an_inverted_range_page_and_sort()
    {
        var result = _history.Validate(new HistoryQuery
        {
            From = new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero),
            To = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero),
            MinAmount = "50.00",
            MaxAmount = "10.00",
            Page = 0,
            PageSize = 101,
            Sort = "name",
            Direction = "sideways",
            Type = "Payment",
            Status = "Done",
        });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.ErrorMessage.Contains("bitiş", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.ErrorMessage.Contains("Alt tutar", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(HistoryQuery.Page));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(HistoryQuery.PageSize));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(HistoryQuery.Sort));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(HistoryQuery.Direction));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(HistoryQuery.Type));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(HistoryQuery.Status));
    }

    [Fact]
    public void Accepts_an_empty_filter_and_a_closed_amount_window()
    {
        var result = _history.Validate(new HistoryQuery
        {
            From = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero),
            To = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero),
            MinAmount = "0.00",
            MaxAmount = "10.50",
            Page = 1,
            PageSize = 20,
            Sort = "amount",
            Direction = "asc",
            Type = "Deposit",
            Status = "Failed",
        });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Report_period_must_be_day_week_or_month()
    {
        Assert.False(_reports.Validate(new ReportQuery
        {
            From = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
            To = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero),
        }).IsValid);

        Assert.False(_periods.Validate(new PeriodReportQuery { Granularity = "year" }).IsValid);
        Assert.True(_periods.Validate(new PeriodReportQuery { Granularity = "week" }).IsValid);
    }
}
