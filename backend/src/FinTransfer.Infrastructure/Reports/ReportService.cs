using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Reports;
using FinTransfer.Domain;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.History;
using FinTransfer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinTransfer.Infrastructure.Reports;

public sealed class ReportService : IReportService
{
    private readonly AppDbContext _database;
    private readonly HistoryService _history;

    public ReportService(AppDbContext database, HistoryService history)
    {
        _database = database;
        _history = history;
    }

    public async Task<ReportSummaryResponse> SummaryAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var accountIds = await _history.VisibleAccountIdsAsync(query.AccountId, cancellationToken);
        if (accountIds.Length == 0)
        {
            return EmptySummary();
        }

        var inflow = await SumEntriesAsync(accountIds, EntryDirection.Credit, query, cancellationToken);
        var outflow = await SumEntriesAsync(accountIds, EntryDirection.Debit, query, cancellationToken);
        var totals = await StatusTotalsAsync(accountIds, query, cancellationToken);
        return new ReportSummaryResponse(
            Money.Format(inflow),
            Money.Format(outflow),
            Money.Format(inflow - outflow),
            totals.SucceededCount,
            Money.Format(totals.SucceededTotal),
            totals.FailedCount,
            Money.Format(totals.FailedTotal));
    }

    public async Task<IReadOnlyList<PeriodBucketResponse>> PeriodsAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var granularity = query.Granularity ?? "day";
        var accountIds = await _history.VisibleAccountIdsAsync(query.AccountId, cancellationToken);
        if (accountIds.Length == 0)
        {
            return [];
        }

        var flows = await EntryQuery(accountIds, query)
            .GroupBy(entry => new
            {
                Period = PostgresDate.Truncate(granularity, entry.CreatedAt),
                entry.Direction,
            })
            .Select(group => new
            {
                group.Key.Period,
                group.Key.Direction,
                Total = group.Sum(entry => entry.Amount),
            })
            .ToListAsync(cancellationToken);

        var counts = await TransactionQuery(accountIds, query)
            .GroupBy(transaction => new
            {
                Period = PostgresDate.Truncate(granularity, transaction.CreatedAt),
                transaction.Status,
            })
            .Select(group => new
            {
                group.Key.Period,
                group.Key.Status,
                Count = group.Count(),
            })
            .ToListAsync(cancellationToken);

        var periods = flows.Select(flow => flow.Period)
            .Concat(counts.Select(count => count.Period))
            .Distinct()
            .OrderBy(period => period)
            .Select(period =>
            {
                var inflow = flows.Where(flow => flow.Period == period && flow.Direction == EntryDirection.Credit).Sum(flow => flow.Total);
                var outflow = flows.Where(flow => flow.Period == period && flow.Direction == EntryDirection.Debit).Sum(flow => flow.Total);
                var succeeded = counts.Where(count => count.Period == period && count.Status == TransactionStatus.Succeeded).Sum(count => count.Count);
                var failed = counts.Where(count => count.Period == period && count.Status == TransactionStatus.Failed).Sum(count => count.Count);
                return new PeriodBucketResponse(period, Money.Format(inflow), Money.Format(outflow), succeeded, failed);
            })
            .ToArray();

        return periods;
    }

    public async Task<IReadOnlyList<AccountMovementResponse>> AccountMovementsAsync(ReportQuery query, CancellationToken cancellationToken)
    {
        var accountIds = await _history.VisibleAccountIdsAsync(query.AccountId, cancellationToken);
        if (accountIds.Length == 0)
        {
            return [];
        }

        var accounts = await _database.Accounts.AsNoTracking()
            .Where(account => accountIds.Contains(account.Id))
            .OrderBy(account => account.CreatedAt)
            .Select(account => new { account.Id, account.AccountNumber, account.Name })
            .ToListAsync(cancellationToken);

        var flows = await EntryQuery(accountIds, query)
            .GroupBy(entry => new { entry.AccountId, entry.Direction })
            .Select(group => new
            {
                group.Key.AccountId,
                group.Key.Direction,
                Total = group.Sum(entry => entry.Amount),
            })
            .ToListAsync(cancellationToken);

        var asSource = await TransactionQuery(accountIds, query)
            .Where(transaction => accountIds.Contains(transaction.SourceAccountId))
            .GroupBy(transaction => new { transaction.SourceAccountId, transaction.Status })
            .Select(group => new StatusCount(group.Key.SourceAccountId, group.Key.Status, group.Count()))
            .ToListAsync(cancellationToken);

        var asDestination = await TransactionQuery(accountIds, query)
            .Where(transaction => accountIds.Contains(transaction.DestinationAccountId))
            .GroupBy(transaction => new { transaction.DestinationAccountId, transaction.Status })
            .Select(group => new StatusCount(group.Key.DestinationAccountId, group.Key.Status, group.Count()))
            .ToListAsync(cancellationToken);

        return accounts.Select(account =>
        {
            var inflow = flows.Where(flow => flow.AccountId == account.Id && flow.Direction == EntryDirection.Credit).Sum(flow => flow.Total);
            var outflow = flows.Where(flow => flow.AccountId == account.Id && flow.Direction == EntryDirection.Debit).Sum(flow => flow.Total);
            var succeeded = Count(asSource, account.Id, TransactionStatus.Succeeded) + Count(asDestination, account.Id, TransactionStatus.Succeeded);
            var failed = Count(asSource, account.Id, TransactionStatus.Failed) + Count(asDestination, account.Id, TransactionStatus.Failed);
            return new AccountMovementResponse(
                account.Id,
                account.AccountNumber,
                account.Name,
                Money.Format(inflow),
                Money.Format(outflow),
                Money.Format(inflow - outflow),
                succeeded,
                failed);
        }).ToArray();
    }

    private async Task<decimal> SumEntriesAsync(
        Guid[] accountIds,
        EntryDirection direction,
        ReportQuery query,
        CancellationToken cancellationToken)
    {
        var total = await EntryQuery(accountIds, query)
            .Where(entry => entry.Direction == direction)
            .SumAsync(entry => (decimal?)entry.Amount, cancellationToken);
        return total ?? 0m;
    }

    private async Task<(int SucceededCount, decimal SucceededTotal, int FailedCount, decimal FailedTotal)> StatusTotalsAsync(
        Guid[] accountIds,
        ReportQuery query,
        CancellationToken cancellationToken)
    {
        var rows = await TransactionQuery(accountIds, query)
            .GroupBy(transaction => transaction.Status)
            .Select(group => new
            {
                Status = group.Key,
                Count = group.Count(),
                Total = group.Sum(transaction => transaction.Amount),
            })
            .ToListAsync(cancellationToken);

        var succeeded = rows.SingleOrDefault(row => row.Status == TransactionStatus.Succeeded);
        var failed = rows.SingleOrDefault(row => row.Status == TransactionStatus.Failed);
        return (succeeded?.Count ?? 0, succeeded?.Total ?? 0m, failed?.Count ?? 0, failed?.Total ?? 0m);
    }

    private IQueryable<TransactionEntry> EntryQuery(Guid[] accountIds, ReportQuery query)
    {
        var entries = _database.TransactionEntries.AsNoTracking()
            .Where(entry => accountIds.Contains(entry.AccountId));
        if (query.From is DateTimeOffset from)
        {
            entries = entries.Where(entry => entry.CreatedAt >= from);
        }

        if (query.To is DateTimeOffset to)
        {
            entries = entries.Where(entry => entry.CreatedAt < to);
        }

        return entries;
    }

    private IQueryable<Transaction> TransactionQuery(Guid[] accountIds, ReportQuery query)
    {
        var transactions = _database.Transactions.AsNoTracking()
            .Where(transaction => accountIds.Contains(transaction.SourceAccountId) || accountIds.Contains(transaction.DestinationAccountId));
        if (query.From is DateTimeOffset from)
        {
            transactions = transactions.Where(transaction => transaction.CreatedAt >= from);
        }

        if (query.To is DateTimeOffset to)
        {
            transactions = transactions.Where(transaction => transaction.CreatedAt < to);
        }

        return transactions;
    }

    private static int Count(IEnumerable<StatusCount> rows, Guid accountId, TransactionStatus status)
    {
        return rows.Where(row => row.AccountId == accountId && row.Status == status).Sum(row => row.Count);
    }

    private sealed record StatusCount(Guid AccountId, TransactionStatus Status, int Count);

    private static ReportSummaryResponse EmptySummary()
    {
        return new ReportSummaryResponse(Money.Format(0), Money.Format(0), Money.Format(0), 0, Money.Format(0), 0, Money.Format(0));
    }
}
