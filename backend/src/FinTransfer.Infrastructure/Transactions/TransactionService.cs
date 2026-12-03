using System.Data;
using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Auth;
using FinTransfer.Application.Transactions;
using FinTransfer.Domain;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Domain.Exceptions;
using FinTransfer.Infrastructure.Auth;
using FinTransfer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FinTransfer.Infrastructure.Transactions;

public sealed class TransactionService : ITransactionService
{
    private readonly AppDbContext _database;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;
    private readonly ILogger<TransactionService> _logger;

    public TransactionService(
        AppDbContext database,
        ICurrentUser currentUser,
        TimeProvider time,
        ILogger<TransactionService> logger)
    {
        _database = database;
        _currentUser = currentUser;
        _time = time;
        _logger = logger;
    }

    public Task<TransactionResponse> DepositAsync(DepositRequest request, string idempotencyKey, CancellationToken cancellationToken)
    {
        return ExecuteAsync(
            TransactionType.Deposit,
            MoneyInput.Parse(request.Amount),
            request.AccountId,
            destinationAccountId: null,
            destinationAccountNumber: null,
            idempotencyKey,
            attempt: 0,
            cancellationToken);
    }

    public Task<TransactionResponse> WithdrawAsync(WithdrawRequest request, string idempotencyKey, CancellationToken cancellationToken)
    {
        return ExecuteAsync(
            TransactionType.Withdraw,
            MoneyInput.Parse(request.Amount),
            request.AccountId,
            destinationAccountId: null,
            destinationAccountNumber: null,
            idempotencyKey,
            attempt: 0,
            cancellationToken);
    }

    public Task<TransactionResponse> TransferAsync(TransferRequest request, string idempotencyKey, CancellationToken cancellationToken)
    {
        return ExecuteAsync(
            TransactionType.Transfer,
            MoneyInput.Parse(request.Amount),
            request.SourceAccountId,
            request.DestinationAccountId,
            request.DestinationAccountNumber,
            idempotencyKey,
            attempt: 0,
            cancellationToken);
    }

    public async Task<TransactionResponse> GetAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        var actorId = RequireActor(moneyMovement: false);
        var transaction = await _database.Transactions
            .AsNoTracking()
            .Include(item => item.Entries)
            .SingleOrDefaultAsync(item => item.Id == transactionId, cancellationToken);
        if (transaction is null)
        {
            throw new AppException("transaction_not_found", "İşlem bulunamadı.");
        }

        if (!IsBackOffice && !await OwnsTransactionAsync(actorId, transaction, cancellationToken))
        {
            throw new AppException("forbidden", "Bu işlemi görmeye yetkiniz yok.");
        }

        return ToResponse(transaction);
    }

    private async Task<TransactionResponse> ExecuteAsync(
        TransactionType type,
        decimal amount,
        Guid customerAccountId,
        Guid? destinationAccountId,
        string? destinationAccountNumber,
        string idempotencyKey,
        int attempt,
        CancellationToken cancellationToken)
    {
        var actorId = RequireActor(moneyMovement: true);
        var key = NormalizeKey(idempotencyKey);
        var parties = await ResolvePartiesAsync(type, actorId, customerAccountId, destinationAccountId, destinationAccountNumber, cancellationToken);
        var hash = RequestHasher.Compute(type, amount, parties.SourceId, parties.DestinationId);

        var existing = await FindExistingAsync(actorId, key, cancellationToken);
        if (existing is not null)
        {
            return Replay(existing, hash);
        }

        _database.Database.SetCommandTimeout(TimeSpan.FromSeconds(5));
        try
        {
            return await ExecuteInTransactionAsync(
                type,
                amount,
                actorId,
                key,
                hash,
                parties,
                cancellationToken);
        }
        catch (ReferenceCollisionException) when (attempt < 4)
        {
            return await ExecuteAsync(
                type,
                amount,
                customerAccountId,
                destinationAccountId,
                destinationAccountNumber,
                key,
                attempt + 1,
                cancellationToken);
        }
    }

    private async Task<TransactionResponse> ExecuteInTransactionAsync(
        TransactionType type,
        decimal amount,
        Guid actorId,
        string key,
        string hash,
        Parties parties,
        CancellationToken cancellationToken)
    {
        await using var dbTransaction = await _database.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var committed = false;
        try
        {
            var locked = await LockAccountsAsync(parties.SourceId, parties.DestinationId, cancellationToken);
            var alreadyStored = await FindExistingAsync(actorId, key, cancellationToken);
            if (alreadyStored is not null)
            {
                await dbTransaction.RollbackAsync(cancellationToken);
                return Replay(alreadyStored, hash);
            }

            var source = locked[parties.SourceId];
            var destination = locked[parties.DestinationId];
            var now = _time.GetUtcNow();
            var reference = ReferenceNumberGenerator.Next(now);
            var transaction = Transaction.Begin(
                type,
                amount,
                actorId,
                key,
                hash,
                parties.SourceId,
                parties.DestinationId,
                reference,
                now);
            _database.Transactions.Add(transaction);
            try
            {
                await _database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (IsConstraint(exception, "Idempotency"))
            {
                await dbTransaction.RollbackAsync(cancellationToken);
                _database.ChangeTracker.Clear();
                var raced = await FindExistingAsync(actorId, key, cancellationToken);
                if (raced is null)
                {
                    throw new AppException("concurrency_conflict", "Eşzamanlı işlem çakışması oluştu. Aynı Idempotency-Key ile yeniden deneyin.");
                }

                return Replay(raced, hash);
            }
            catch (DbUpdateException exception) when (IsConstraint(exception, "ReferenceNumber"))
            {
                await dbTransaction.RollbackAsync(cancellationToken);
                _database.ChangeTracker.Clear();
                throw new ReferenceCollisionException();
            }

            var legs = Legs(type, source, destination, amount);

            try
            {
                transaction.Post(legs);
            }
            catch (DomainException exception) when (exception.Code is "insufficient_balance" or "account_not_active")
            {
                transaction.Fail(exception.Code, exception.Message);
                await _database.SaveChangesAsync(cancellationToken);
                await dbTransaction.CommitAsync(cancellationToken);
                committed = true;
                _logger.LogInformation(
                    "İşlem reddedildi. TransactionId: {TransactionId} Code: {Code}",
                    transaction.Id,
                    exception.Code);
                throw new AppException(exception.Code, exception.Message);
            }

            await _database.SaveChangesAsync(cancellationToken);
            LedgerDiagnostics.ThrowIfArmed(key);
            await dbTransaction.CommitAsync(cancellationToken);
            committed = true;
            _logger.LogInformation(
                "İşlem tamamlandı. TransactionId: {TransactionId} Type: {Type}",
                transaction.Id,
                type);
            return ToResponse(transaction);
        }
        catch (ReferenceCollisionException)
        {
            await SafeRollbackAsync(dbTransaction, cancellationToken);
            throw;
        }
        catch (Exception exception) when (!committed && exception is not AppException)
        {
            await SafeRollbackAsync(dbTransaction, cancellationToken);
            if (IsConcurrency(exception))
            {
                throw new AppException("concurrency_conflict", "Hesap kilidi tamamlanamadı. Aynı Idempotency-Key ile yeniden deneyin.");
            }

            throw;
        }
    }

    private sealed class ReferenceCollisionException : Exception
    {
    }

    private async Task<IReadOnlyDictionary<Guid, Account>> LockAccountsAsync(
        Guid sourceId,
        Guid destinationId,
        CancellationToken cancellationToken)
    {
        foreach (var accountId in AccountLockOrder.Ascending(sourceId, destinationId))
        {
            await LockRowAsync(accountId, cancellationToken);
        }

        var ids = AccountLockOrder.Ascending(sourceId, destinationId);
        var accounts = await _database.Accounts
            .Where(account => ids.Contains(account.Id))
            .ToListAsync(cancellationToken);
        if (accounts.Count != ids.Count)
        {
            throw new AppException("account_not_found", "Hesap bulunamadı.");
        }

        return accounts.ToDictionary(account => account.Id);
    }

    private async Task LockRowAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var connection = _database.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.Transaction = _database.Database.CurrentTransaction!.GetDbTransaction();
        command.CommandTimeout = 5;
        command.CommandText = """SELECT "Id" FROM "Accounts" WHERE "Id" = @id FOR UPDATE""";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "id";
        parameter.Value = accountId;
        command.Parameters.Add(parameter);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new AppException("account_not_found", "Hesap bulunamadı.");
        }
    }

    private async Task<Parties> ResolvePartiesAsync(
        TransactionType type,
        Guid actorId,
        Guid customerAccountId,
        Guid? destinationAccountId,
        string? destinationAccountNumber,
        CancellationToken cancellationToken)
    {
        var customerAccount = await _database.Accounts
            .AsNoTracking()
            .SingleOrDefaultAsync(account => account.Id == customerAccountId, cancellationToken);
        if (customerAccount is null || customerAccount.Type != AccountType.CustomerLiability)
        {
            throw new AppException("account_not_found", "Hesap bulunamadı.");
        }

        if (customerAccount.CustomerId != actorId)
        {
            throw new AppException("forbidden", "Yalnızca kendi hesabınızdan işlem başlatabilirsiniz.");
        }

        var cash = await _database.Accounts
            .AsNoTracking()
            .SingleAsync(account => account.AccountNumber == DevSeed.CashAccountNumber, cancellationToken);

        if (type == TransactionType.Deposit)
        {
            return new Parties(cash.Id, customerAccount.Id);
        }

        if (type == TransactionType.Withdraw)
        {
            return new Parties(customerAccount.Id, cash.Id);
        }

        var destination = await ResolveDestinationAsync(actorId, customerAccount.Id, destinationAccountId, destinationAccountNumber, cancellationToken);
        if (destination.Id == customerAccount.Id)
        {
            throw new AppException("accounts_must_differ", "Kaynak ve hedef hesap aynı olamaz.");
        }

        return new Parties(customerAccount.Id, destination.Id);
    }

    private async Task<Account> ResolveDestinationAsync(
        Guid actorId,
        Guid sourceAccountId,
        Guid? destinationAccountId,
        string? destinationAccountNumber,
        CancellationToken cancellationToken)
    {
        Account? byId = null;
        if (destinationAccountId is Guid id)
        {
            byId = await _database.Accounts.AsNoTracking().SingleOrDefaultAsync(account => account.Id == id, cancellationToken);
            if (byId is null || byId.Type != AccountType.CustomerLiability)
            {
                throw new AppException("account_not_found", "Hedef hesap bulunamadı.");
            }
        }

        Account? byNumber = null;
        if (!string.IsNullOrWhiteSpace(destinationAccountNumber))
        {
            var number = Account.NormalizeAccountNumber(destinationAccountNumber);
            byNumber = await _database.Accounts.AsNoTracking()
                .SingleOrDefaultAsync(account => account.AccountNumber == number, cancellationToken);
            if (byNumber is null || byNumber.Type != AccountType.CustomerLiability)
            {
                throw new AppException("account_not_found", "Hedef hesap bulunamadı.");
            }
        }

        if (byId is not null && byNumber is not null && byId.Id != byNumber.Id)
        {
            throw new AppException("accounts_must_differ", "Hedef kimliği ile hesap numarası aynı hesabı göstermiyor.");
        }

        var destination = byId ?? byNumber ?? throw new AppException("account_not_found", "Hedef hesap bulunamadı.");
        if (destination.Id == sourceAccountId)
        {
            throw new AppException("accounts_must_differ", "Kaynak ve hedef hesap aynı olamaz.");
        }

        _ = actorId;
        return destination;
    }

    private static IReadOnlyList<LedgerLeg> Legs(TransactionType type, Account source, Account destination, decimal amount)
    {
        return type switch
        {
            TransactionType.Deposit =>
            [
                new LedgerLeg(source, EntryDirection.Debit, amount),
                new LedgerLeg(destination, EntryDirection.Credit, amount),
            ],
            TransactionType.Withdraw =>
            [
                new LedgerLeg(source, EntryDirection.Debit, amount),
                new LedgerLeg(destination, EntryDirection.Credit, amount),
            ],
            _ =>
            [
                new LedgerLeg(source, EntryDirection.Debit, amount),
                new LedgerLeg(destination, EntryDirection.Credit, amount),
            ],
        };
    }

    private async Task<Transaction?> FindExistingAsync(Guid actorId, string key, CancellationToken cancellationToken)
    {
        return await _database.Transactions
            .Include(transaction => transaction.Entries)
            .SingleOrDefaultAsync(
                transaction => transaction.InitiatedByCustomerId == actorId && transaction.IdempotencyKey == key,
                cancellationToken);
    }

    private static TransactionResponse Replay(Transaction existing, string hash)
    {
        if (!existing.MatchesRequest(hash))
        {
            throw new AppException("idempotency_conflict", "Bu Idempotency-Key farklı bir istekle kullanılmış.");
        }

        if (existing.Status == TransactionStatus.Failed)
        {
            throw new AppException(
                existing.FailureCode ?? "transaction_failed",
                existing.FailureMessage ?? "İşlem daha önce reddedilmiş.");
        }

        return ToResponse(existing);
    }

    private async Task<bool> OwnsTransactionAsync(Guid actorId, Transaction transaction, CancellationToken cancellationToken)
    {
        var owned = await _database.Accounts.AsNoTracking().AnyAsync(
            account =>
                (account.Id == transaction.SourceAccountId || account.Id == transaction.DestinationAccountId)
                && account.CustomerId == actorId,
            cancellationToken);
        return owned;
    }

    private Guid RequireActor(bool moneyMovement)
    {
        if (_currentUser.CustomerId is not Guid customerId)
        {
            throw new AppException("unauthorized", "Oturum bulunamadı.");
        }

        if (moneyMovement && IsBackOffice)
        {
            throw new AppException("forbidden", "Operasyon müşteri parası hareket ettiremez.");
        }

        return customerId;
    }

    private bool IsBackOffice =>
        string.Equals(_currentUser.Role, nameof(CustomerRole.BackOffice), StringComparison.Ordinal);

    private static string NormalizeKey(string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            throw new AppException("idempotency_key_required", "Idempotency-Key başlığı zorunludur.");
        }

        var key = idempotencyKey.Trim();
        if (key.Length > FieldLengths.IdempotencyKey || key.Any(char.IsWhiteSpace))
        {
            throw new AppException("idempotency_key_required", "Idempotency-Key boşluk içeremez ve 64 karakteri aşamaz.");
        }

        return key;
    }

    private static TransactionResponse ToResponse(Transaction transaction)
    {
        var entries = transaction.Entries
            .OrderBy(entry => entry.LineNumber)
            .Select(entry => new TransactionEntryResponse(
                entry.Id,
                entry.AccountId,
                entry.Direction.ToString(),
                Money.Format(entry.Amount),
                entry.LineNumber))
            .ToArray();

        return new TransactionResponse(
            transaction.Id,
            transaction.ReferenceNumber,
            transaction.Type.ToString(),
            transaction.Status.ToString(),
            Money.Format(transaction.Amount),
            transaction.SourceAccountId,
            transaction.DestinationAccountId,
            transaction.FailureCode,
            transaction.CreatedAt,
            entries);
    }

    private static bool IsConstraint(DbUpdateException exception, string namePart)
    {
        return exception.InnerException is PostgresException postgres
            && postgres.SqlState == PostgresErrorCodes.UniqueViolation
            && postgres.ConstraintName is not null
            && postgres.ConstraintName.Contains(namePart, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsConcurrency(Exception exception)
    {
        if (exception is PostgresException postgres && postgres.SqlState is "40P01" or "55P03")
        {
            return true;
        }

        return exception.InnerException is not null && IsConcurrency(exception.InnerException);
    }

    private static async Task SafeRollbackAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        try
        {
            await transaction.RollbackAsync(cancellationToken);
        }
        catch (Exception)
        {
            // Transaction zaten düşmüş olabilir. Asıl hata yukarıda fırlatılır.
        }
    }

    private readonly record struct Parties(Guid SourceId, Guid DestinationId);
}
