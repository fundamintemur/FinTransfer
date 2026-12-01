using FinTransfer.Application.History;
using FinTransfer.Application.Reports;

namespace FinTransfer.Application.Abstractions;

public interface IHistoryService
{
    Task<PagedResult<TransactionListItemResponse>> ListForAccountAsync(
        Guid accountId,
        HistoryQuery query,
        CancellationToken cancellationToken);

    Task<PagedResult<TransactionListItemResponse>> ListVisibleAsync(
        HistoryQuery query,
        CancellationToken cancellationToken);
}

public interface IReportService
{
    Task<ReportSummaryResponse> SummaryAsync(ReportQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyList<PeriodBucketResponse>> PeriodsAsync(ReportQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccountMovementResponse>> AccountMovementsAsync(ReportQuery query, CancellationToken cancellationToken);
}
