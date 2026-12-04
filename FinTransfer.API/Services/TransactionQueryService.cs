using FinTransfer.API.Data;
using FinTransfer.API.DTOs;
using FinTransfer.API.Helpers;
using FinTransfer.API.Models;
using Microsoft.EntityFrameworkCore;

namespace FinTransfer.API.Services;

public class TransactionQueryService(AppDbContext db)
{
    /// <summary>
    /// Müşteri; kendi hesabından çıkan tüm işlemleri, hesabına gelenlerin ise yalnızca başarılı olanlarını görür.
    /// (Başkasının "yetersiz bakiye" hatası alıcıya gösterilmez.)
    /// </summary>
    private IQueryable<Transaction> VisibleTo(CurrentUser user)
    {
        var query = db.Transactions.AsNoTracking();
        if (user.IsAdmin) return query;
        var customerId = user.CustomerId;
        return query.Where(t =>
            (t.SourceAccount != null && t.SourceAccount.CustomerId == customerId) ||
            (t.DestinationAccount != null && t.DestinationAccount.CustomerId == customerId
                && (t.SourceAccountId == null || t.Status == TransactionStatus.Completed)));
    }

    public async Task<PagedResponse<TransactionResponse>> ListAsync(TransactionQuery filter, CurrentUser user, CancellationToken ct)
    {
        if (filter.From > filter.To) throw ApiException.BadRequest("Başlangıç tarihi bitiş tarihinden sonra olamaz.");
        // Tutar aralığı uçlar dahil: 25–50 filtresi 25 ve 50 tutarlı işlemleri de getirir.
        if (filter.MinAmount is < 0) throw ApiException.BadRequest("Minimum tutar negatif olamaz.");
        if (filter.MaxAmount is < 0) throw ApiException.BadRequest("Maksimum tutar negatif olamaz.");
        if (filter.MinAmount is { } minAmount && filter.MaxAmount is { } maxAmount && minAmount > maxAmount)
            throw ApiException.BadRequest("Minimum tutar, maksimum tutardan büyük olamaz.");

        var query = VisibleTo(user);
        if (filter.Type is { } type) query = query.Where(t => t.Type == type);
        if (filter.Status is { } status) query = query.Where(t => t.Status == status);
        if (filter.AccountId is { } accountId)
            query = query.Where(t => t.SourceAccountId == accountId || t.DestinationAccountId == accountId);
        if (filter.MinAmount is { } lowerBound) query = query.Where(t => t.Amount >= lowerBound);
        if (filter.MaxAmount is { } upperBound) query = query.Where(t => t.Amount <= upperBound);
        // Npgsql, timestamptz parametrelerinde yalnızca UTC kabul eder.
        if (filter.From is { } from)
        {
            var fromUtc = from.UtcDateTime;
            query = query.Where(t => t.CreatedAt >= fromUtc);
        }
        if (filter.To is { } to)
        {
            var toUtc = to.UtcDateTime;
            query = query.Where(t => t.CreatedAt <= toUtc);
        }

        var total = await query.CountAsync(ct);
        var ordered = (filter.SortBy, filter.SortDirection) switch
        {
            ("amount", "asc") => query.OrderBy(t => t.Amount).ThenBy(t => t.Id),
            ("amount", _) => query.OrderByDescending(t => t.Amount).ThenBy(t => t.Id),
            (_, "asc") => query.OrderBy(t => t.CreatedAt).ThenBy(t => t.Id),
            _ => query.OrderByDescending(t => t.CreatedAt).ThenBy(t => t.Id)
        };

        var pageItems = await WithDetails(ordered.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)).ToListAsync(ct);
        return new PagedResponse<TransactionResponse>(pageItems.Select(t => Map(t, user)).ToList(), filter.Page, filter.PageSize, total);
    }

    public async Task<TransactionResponse> GetAsync(Guid id, CurrentUser user, CancellationToken ct)
    {
        var transaction = await WithDetails(VisibleTo(user).Where(t => t.Id == id)).FirstOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("İşlem");
        return Map(transaction, user);
    }

    private static IQueryable<Transaction> WithDetails(IQueryable<Transaction> query) => query
        .Include(t => t.SourceAccount)
        .Include(t => t.DestinationAccount)
        .Include(t => t.Entries).ThenInclude(e => e.Account);

    private static TransactionResponse Map(Transaction t, CurrentUser user) => new(
        t.Id, t.ReferenceNumber, t.Type, t.Status, t.Amount, t.Currency,
        t.SourceAccount?.AccountNumber, t.DestinationAccount?.AccountNumber,
        t.Description, t.FailureReason, t.CreatedAt,
        // Karşı tarafın bakiyesi (BalanceAfter) asla gösterilmez.
        t.Entries.Where(e => user.CanAccessCustomer(e.Account!.CustomerId))
            .OrderBy(e => e.Direction)
            .Select(e => new EntryResponse(e.AccountId, e.Account!.AccountNumber, e.Direction, e.Amount, e.BalanceAfter))
            .ToList());
}
