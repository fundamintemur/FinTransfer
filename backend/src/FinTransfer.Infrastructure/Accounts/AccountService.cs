using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Access;
using FinTransfer.Application.Accounts;
using FinTransfer.Application.Auth;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Domain;
using FinTransfer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FinTransfer.Infrastructure.Accounts;

public sealed class AccountService : IAccountService
{
    private readonly AppDbContext _database;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;
    private readonly ILogger<AccountService> _logger;

    public AccountService(
        AppDbContext database,
        ICurrentUser currentUser,
        TimeProvider time,
        ILogger<AccountService> logger)
    {
        _database = database;
        _currentUser = currentUser;
        _time = time;
        _logger = logger;
    }

    public async Task<AccountResponse> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var actorId = RequireActor();
        var ownerId = ResolveOwner(actorId, request.CustomerId);
        var owner = await _database.Customers.SingleOrDefaultAsync(customer => customer.Id == ownerId, cancellationToken);
        if (owner is null || owner.Role == CustomerRole.System)
        {
            throw new AppException("customer_not_found", "Müşteri bulunamadı.");
        }

        if (!owner.IsActive)
        {
            throw new AppException("customer_inactive", "Pasif müşteriye hesap açılamaz.");
        }

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var account = Account.Open(
                owner.Id,
                AccountNumberGenerator.Next(),
                request.Name,
                AccountType.CustomerLiability,
                _time.GetUtcNow());
            _database.Accounts.Add(account);
            try
            {
                await _database.SaveChangesAsync(cancellationToken);
                _logger.LogInformation("Hesap açıldı. AccountId: {AccountId} CustomerId: {CustomerId}", account.Id, owner.Id);
                return AccountMapper.ToResponse(account);
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception) && attempt < 5)
            {
                _database.Entry(account).State = EntityState.Detached;
            }
        }

        throw new AppException("account_number_collision", "Hesap numarası üretilemedi. Yeniden deneyin.");
    }

    public async Task<IReadOnlyList<AccountResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var actorId = RequireActor();
        var query = _database.Accounts
            .AsNoTracking()
            .Where(account => account.Type == AccountType.CustomerLiability);

        if (!IsBackOffice)
        {
            query = query.Where(account => account.CustomerId == actorId);
        }

        var accounts = await query.OrderBy(account => account.CreatedAt).ToListAsync(cancellationToken);
        return accounts.Select(AccountMapper.ToResponse).ToArray();
    }

    public async Task<AccountResponse> GetAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await FindVisibleAccountAsync(accountId, cancellationToken);
        return AccountMapper.ToResponse(account);
    }

    public async Task<BalanceResponse> GetBalanceAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await FindVisibleAccountAsync(accountId, cancellationToken);
        return new BalanceResponse(account.Id, Money.Format(account.Balance), Money.CurrencyCode);
    }

    public async Task<AccountResponse> ChangeStatusAsync(
        Guid accountId,
        ChangeAccountStatusRequest request,
        CancellationToken cancellationToken)
    {
        var account = await FindVisibleAccountAsync(accountId, cancellationToken);
        var status = Enum.Parse<AccountStatus>(request.Status, ignoreCase: true);
        if (status == AccountStatus.Passive)
        {
            account.Deactivate();
        }
        else
        {
            account.Activate();
        }

        await _database.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Hesap durumu değişti. AccountId: {AccountId} Status: {Status}", account.Id, account.Status);
        return AccountMapper.ToResponse(account);
    }

    private async Task<Account> FindVisibleAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await _database.Accounts.SingleOrDefaultAsync(item => item.Id == accountId, cancellationToken);
        if (account is null)
        {
            throw new AppException("account_not_found", "Hesap bulunamadı.");
        }

        ResourceAccess.EnsureAccountVisible(IsBackOffice, RequireActor(), account);
        return account;
    }

    private Guid ResolveOwner(Guid actorId, Guid? requestedCustomerId)
    {
        if (!IsBackOffice)
        {
            if (requestedCustomerId is Guid ownerId && ownerId != actorId)
            {
                throw new AppException("forbidden", "Başka bir müşteri adına hesap açılamaz.");
            }

            return actorId;
        }

        if (requestedCustomerId is not Guid customerId)
        {
            throw new AppException("customer_required", "Operasyon hesabı bir müşteri için açar.");
        }

        return customerId;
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

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgres
            && postgres.SqlState == PostgresErrorCodes.UniqueViolation;
    }
}
