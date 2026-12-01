namespace FinTransfer.Application.Reports;

public class ReportQuery
{
    public DateTimeOffset? From { get; set; }

    public DateTimeOffset? To { get; set; }

    public Guid? AccountId { get; set; }

    public string? Granularity { get; set; }
}

public sealed record ReportSummaryResponse(
    string TotalInflow,
    string TotalOutflow,
    string NetFlow,
    int SucceededCount,
    string SucceededTotal,
    int FailedCount,
    string FailedTotal);

public sealed record PeriodBucketResponse(
    DateTimeOffset PeriodStart,
    string TotalInflow,
    string TotalOutflow,
    int SucceededCount,
    int FailedCount);

public sealed record AccountMovementResponse(
    Guid AccountId,
    string AccountNumber,
    string Name,
    string TotalInflow,
    string TotalOutflow,
    string NetFlow,
    int SucceededCount,
    int FailedCount);
