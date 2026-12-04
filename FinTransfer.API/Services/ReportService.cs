using FinTransfer.API.Data;
using FinTransfer.API.DTOs;
using FinTransfer.API.Helpers;
using FinTransfer.API.Models;
using Microsoft.EntityFrameworkCore;

namespace FinTransfer.API.Services;

/// <summary>Gün/hafta/ay ve hesap bazlı özetler. Saat dilimi Reports:TimeZone (varsayılan Europe/Istanbul).</summary>
public class ReportService(AppDbContext db, IConfiguration config)
{
    private string ZoneId => config["Reports:TimeZone"] ?? "Europe/Istanbul";
    private TimeZoneInfo Zone => TimeZoneInfo.FindSystemTimeZoneById(ZoneId);

    public DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone));

    public async Task<PeriodReportResponse> PeriodAsync(PeriodKind kind, DateOnly date, CurrentUser user, CancellationToken ct)
    {
        EnsureDate(date);
        var period = ReportPeriod.For(kind, date, Zone);

        // Admin için kapsam tüm hesaplar, müşteri için yalnızca kendi hesaplarıdır.
        var accountsQuery = db.Accounts.AsNoTracking();
        if (!user.IsAdmin) accountsQuery = accountsQuery.Where(a => a.CustomerId == user.CustomerId);
        var scope = (await accountsQuery.Select(a => a.Id).ToListAsync(ct)).ToHashSet();

        var rows = InPeriod(period);
        if (!user.IsAdmin)
        {
            var ids = scope.ToList();
            rows = rows.Where(t =>
                (t.SourceAccountId != null && ids.Contains(t.SourceAccountId.Value)) ||
                (t.DestinationAccountId != null && ids.Contains(t.DestinationAccountId.Value)
                    && (t.SourceAccountId == null || t.Status == TransactionStatus.Completed)));
        }

        var summary = ReportCalculator.Calculate(await Project(rows).ToListAsync(ct), scope.Contains);
        return new PeriodReportResponse(period.StartDate, period.EndDate, ZoneId, summary);
    }

    public async Task<AccountReportResponse> AccountAsync(Guid accountId, DateOnly from, DateOnly to,
        CurrentUser user, CancellationToken ct)
    {
        EnsureDate(from);
        EnsureDate(to);
        if (from > to || to.DayNumber - from.DayNumber > 366)
            throw ApiException.BadRequest("Tarih aralığı geçersiz; en fazla 367 günlük bir aralık seçilebilir.");

        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId, ct);
        if (account is null || !user.CanAccessCustomer(account.CustomerId)) throw ApiException.NotFound("Hesap");

        var first = ReportPeriod.For(PeriodKind.Daily, from, Zone);
        var last = ReportPeriod.For(PeriodKind.Daily, to, Zone);
        var rows = InPeriod(new ReportPeriod(from, to, first.StartUtc, last.EndUtc)).Where(t =>
            t.SourceAccountId == accountId ||
            (t.DestinationAccountId == accountId
                && (t.SourceAccountId == null || t.Status == TransactionStatus.Completed)));

        var summary = ReportCalculator.Calculate(await Project(rows).ToListAsync(ct), id => id == accountId);
        return new AccountReportResponse(account.Id, account.AccountNumber, account.Currency, from, to, ZoneId, summary);
    }

    private static void EnsureDate(DateOnly date)
    {
        if (date.Year is < 2000 or > 2100) throw ApiException.BadRequest("Tarih 2000 ile 2100 arasında olmalı.");
    }

    private IQueryable<Transaction> InPeriod(ReportPeriod period)
    {
        var (start, end) = (period.StartUtc, period.EndUtc);
        return db.Transactions.AsNoTracking().Where(t => t.CreatedAt >= start && t.CreatedAt < end);
    }

    private static IQueryable<ReportRow> Project(IQueryable<Transaction> transactions) => transactions.Select(t =>
        new ReportRow(t.Type, t.Status, t.Amount, t.Currency, t.SourceAccountId, t.DestinationAccountId));
}
