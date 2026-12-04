using FinTransfer.API.Models;

namespace FinTransfer.API.Helpers;

public record ReportRow(TransactionType Type, TransactionStatus Status, decimal Amount, string Currency,
    Guid? SourceAccountId, Guid? DestinationAccountId);

public record CurrencyTotals(string Currency, decimal TotalInflow, decimal TotalOutflow, decimal NetFlow,
    decimal InternalTransferVolume, int SuccessfulCount, int FailedCount);

public record ReportSummary(int SuccessfulCount, int FailedCount, IReadOnlyList<CurrencyTotals> Totals);

/// <summary>
/// Her işlem tek satır olarak sayılır; bu yüzden transfer iki kez toplanamaz.
/// "Kapsam", raporu alınan hesap kümesidir (tüm sistem, bir müşteri veya tek hesap).
///  - Para kapsama dışarıdan giriyorsa: giriş
///  - Kapsamdan dışarı çıkıyorsa: çıkış
///  - Kapsam içinde yer değiştiriyorsa: yalnızca iç transfer hacmi
/// </summary>
public static class ReportCalculator
{
    public static ReportSummary Calculate(IEnumerable<ReportRow> rows, Func<Guid, bool> inScope)
    {
        var allRows = rows.ToList();
        var totals = allRows.GroupBy(r => r.Currency).OrderBy(g => g.Key).Select(group =>
        {
            decimal inflow = 0, outflow = 0, internalVolume = 0;
            foreach (var row in group.Where(r => r.Status == TransactionStatus.Completed))
            {
                var fromInScope = row.SourceAccountId is { } sourceId && inScope(sourceId);
                var toInScope = row.DestinationAccountId is { } destinationId && inScope(destinationId);
                if (fromInScope && toInScope) internalVolume += row.Amount;
                else if (toInScope) inflow += row.Amount;
                else if (fromInScope) outflow += row.Amount;
            }
            return new CurrencyTotals(group.Key, inflow, outflow, inflow - outflow, internalVolume,
                group.Count(r => r.Status == TransactionStatus.Completed),
                group.Count(r => r.Status == TransactionStatus.Failed));
        }).ToList();

        return new ReportSummary(totals.Sum(t => t.SuccessfulCount), totals.Sum(t => t.FailedCount), totals);
    }
}
