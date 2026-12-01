using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Auth;
using FinTransfer.Application.History;
using FinTransfer.Domain;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinTransfer.Infrastructure.History;

public sealed class HistoryService : IHistoryService
{
    private readonly AppDbContext _database;
    private readonly ICurrentUser _currentUser;

    public HistoryService(AppDbContext database, ICurrentUser currentUser)
    {
        _database = database;
        _currentUser = currentUser;
    }

    public async Task<PagedResult<TransactionListItemResponse>> ListForAccountAsync(
        Guid accountId,
        HistoryQuery query,
        CancellationToken cancellationToken)
    {
        await RequireReadableAccountAsync(accountId, cancellationToken);
        var transactions = _database.Transactions
            .AsNoTracking()
            .Where(transaction => transaction.SourceAccountId == accountId || transaction.DestinationAccountId == accountId);
        return await PageAsync(transactions, query, cancellationToken);
    }

    public async Task<PagedResult<TransactionListItemResponse>> ListVisibleAsync(
        HistoryQuery query,
        CancellationToken cancellationToken)
    {
        var accountIds = await VisibleAccountIdsAsync(specificAccountId: null, cancellationToken);
        var transactions = _database.Transactions
            .AsNoTracking()
            .Where(transaction => accountIds.Contains(transaction.SourceAccountId) || accountIds.Contains(transaction.DestinationAccountId));
        return await PageAsync(transactions, query, cancellationToken);
    }

    private async Task<PagedResult<TransactionListItemResponse>> PageAsync(
        IQueryable<Transaction> transactions,
        HistoryQuery query,
        CancellationToken cancellationToken)
    {
        transactions = ApplyFilters(transactions, query);
        var sort = query.Sort ?? "createdAt";
        var direction = query.Direction ?? "desc";
        transactions = ApplySort(transactions, sort, direction);

        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? 20;
        var totalCount = await transactions.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (totalCount + pageSize - 1) / pageSize;
        var rows = await transactions
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(transaction => new
            {
                transaction.Id,
                transaction.ReferenceNumber,
                transaction.Type,
                transaction.Status,
                transaction.Amount,
                transaction.SourceAccountId,
                transaction.DestinationAccountId,
                transaction.FailureCode,
                transaction.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(row => new TransactionListItemResponse(
            row.Id,
            row.ReferenceNumber,
            row.Type.ToString(),
            row.Status.ToString(),
            Money.Format(row.Amount),
            row.SourceAccountId,
            row.DestinationAccountId,
            row.FailureCode,
            row.CreatedAt)).ToArray();

        return new PagedResult<TransactionListItemResponse>(items, page, pageSize, totalCount, totalPages);
    }

    private static IQueryable<Transaction> ApplyFilters(IQueryable<Transaction> transactions, HistoryQuery query)
    {
        if (query.From is DateTimeOffset from)
        {
            transactions = transactions.Where(transaction => transaction.CreatedAt >= from);
        }

        if (query.To is DateTimeOffset to)
        {
            transactions = transactions.Where(transaction => transaction.CreatedAt < to);
        }

        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            var type = Enum.Parse<TransactionType>(query.Type);
            transactions = transactions.Where(transaction => transaction.Type == type);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = Enum.Parse<TransactionStatus>(query.Status);
            transactions = transactions.Where(transaction => transaction.Status == status);
        }

        if (HistoryQueryValidator.TryParse(query.MinAmount, out var min))
        {
            transactions = transactions.Where(transaction => transaction.Amount >= min);
        }

        if (HistoryQueryValidator.TryParse(query.MaxAmount, out var max))
        {
            transactions = transactions.Where(transaction => transaction.Amount <= max);
        }

        return transactions;
    }

    private static IQueryable<Transaction> ApplySort(IQueryable<Transaction> transactions, string sort, string direction)
    {
        var descending = direction.Equals("desc", StringComparison.Ordinal);
        return (sort, descending) switch
        {
            ("createdAt", false) => transactions.OrderBy(transaction => transaction.CreatedAt).ThenBy(transaction => transaction.Id),
            ("createdAt", true) => transactions.OrderByDescending(transaction => transaction.CreatedAt).ThenByDescending(transaction => transaction.Id),
            ("amount", false) => transactions.OrderBy(transaction => transaction.Amount).ThenBy(transaction => transaction.Id),
            ("amount", true) => transactions.OrderByDescending(transaction => transaction.Amount).ThenByDescending(transaction => transaction.Id),
            _ => throw new AppException("validation_error", "Sıralama createdAt veya amount olmalıdır."),
        };
    }

    internal async Task<Account> RequireReadableAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await _database.Accounts.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == accountId, cancellationToken);
        if (account is null || account.Type == AccountType.SystemCash)
        {
            throw new AppException("account_not_found", "Hesap bulunamadı.");
        }

        if (!IsBackOffice && account.CustomerId != RequireActor())
        {
            throw new AppException("forbidden", "Bu hesabın hareketini görmeye yetkiniz yok.");
        }

        return account;
    }

    internal async Task<Guid[]> VisibleAccountIdsAsync(Guid? specificAccountId, CancellationToken cancellationToken)
    {
        if (specificAccountId is Guid accountId)
        {
            var account = await RequireReadableAccountAsync(accountId, cancellationToken);
            return [account.Id];
        }

        var actorId = RequireActor();
        var query = _database.Accounts.AsNoTracking().Where(account => account.Type == AccountType.CustomerLiability);
        if (!IsBackOffice)
        {
            query = query.Where(account => account.CustomerId == actorId);
        }

        return await query.Select(account => account.Id).ToArrayAsync(cancellationToken);
    }

    private Guid RequireActor()
    {
        if (_currentUser.CustomerId is not Guid customerId)
        {
            throw new AppException("unauthorized", "Oturum bulunamadı.");
        }

        return customerId;
    }

    private bool IsBackOffice =>
        string.Equals(_currentUser.Role, nameof(CustomerRole.BackOffice), StringComparison.Ordinal);
}
