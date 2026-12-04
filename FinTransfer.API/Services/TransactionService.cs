using System.Data;
using FinTransfer.API.Data;
using FinTransfer.API.DTOs;
using FinTransfer.API.Helpers;
using FinTransfer.API.Models;
using Microsoft.EntityFrameworkCore;

namespace FinTransfer.API.Services;

public record OperationResult(TransactionResponse Transaction, bool Replayed);

/// <summary>
/// Tüm para hareketleri tek akıştan geçer:
///   1) DB transaction başlat
///   2) Idempotency anahtarını kilitle; daha önce işlendiyse eski sonucu dön
///   3) Hesap satırlarını sabit sırayla FOR UPDATE ile kilitle
///   4) Kuralları kilit altındaki güncel veriyle kontrol et
///   5) Bakiye + işlem + muhasebe satırlarını birlikte kaydet, commit et
/// </summary>
public class TransactionService(AppDbContext db, TransactionQueryService queries, ILogger<TransactionService> logger)
{
    private record Command(TransactionType Type, Guid? SourceId, Guid? DestinationId, decimal Amount,
        string? Description, string Key, string Hash);

    public Task<OperationResult> DepositAsync(MoneyRequest depositRequest, string? idempotencyKey, CurrentUser user, CancellationToken ct) =>
        SingleAccountAsync(TransactionType.Deposit, depositRequest, idempotencyKey, user, ct);

    public Task<OperationResult> WithdrawAsync(MoneyRequest withdrawRequest, string? idempotencyKey, CurrentUser user, CancellationToken ct) =>
        SingleAccountAsync(TransactionType.Withdraw, withdrawRequest, idempotencyKey, user, ct);

    private async Task<OperationResult> SingleAccountAsync(TransactionType type, MoneyRequest moneyRequest,
        string? idempotencyKey, CurrentUser user, CancellationToken ct)
    {
        var (amount, validKey, description) = Validate(moneyRequest.Amount, idempotencyKey, moneyRequest.Description);
        var accountId = moneyRequest.AccountId!.Value;
        await EnsureOwnsAccountAsync(accountId, user, ct);

        var isDeposit = type == TransactionType.Deposit;
        var command = new Command(type, isDeposit ? null : accountId, isDeposit ? accountId : null, amount,
            description, validKey, RequestHasher.Hash(type.ToString(), accountId, null, amount, description));
        return await ExecuteAsync(command, user, ct);
    }

    public async Task<OperationResult> TransferAsync(TransferRequest transferRequest, string? idempotencyKey, CurrentUser user,
        CancellationToken ct)
    {
        var (amount, validKey, description) = Validate(transferRequest.Amount, idempotencyKey, transferRequest.Description);
        var sourceId = transferRequest.SourceAccountId!.Value;
        await EnsureOwnsAccountAsync(sourceId, user, ct);

        // Hedef yoksa da işlem "Failed" olarak kaydedilir.
        var destinationId = await db.Accounts.AsNoTracking()
            .Where(a => a.AccountNumber == transferRequest.DestinationAccountNumber)
            .Select(a => (Guid?)a.Id).FirstOrDefaultAsync(ct);

        var command = new Command(TransactionType.Transfer, sourceId, destinationId, amount, description, validKey,
            RequestHasher.Hash("Transfer", sourceId, transferRequest.DestinationAccountNumber, amount, description));
        return await ExecuteAsync(command, user, ct);
    }

    // Idempotency-Key olmadan işlem kabul edilmez; tekrar gönderilen istekler bu anahtarla ayıklanır.
    private static (decimal, string, string?) Validate(decimal? amount, string? idempotencyKey, string? description)
    {
        var error = MoneyRules.ValidateAmount(amount ?? 0);
        if (error is not null) throw ApiException.BadRequest(error);
        var key = idempotencyKey?.Trim();
        if (string.IsNullOrEmpty(key) || key.Length > 100)
            throw ApiException.BadRequest("İstek başlığında Idempotency-Key göndermelisiniz (en fazla 100 karakter).");
        return (amount!.Value, key, string.IsNullOrWhiteSpace(description) ? null : description.Trim());
    }

    private async Task EnsureOwnsAccountAsync(Guid accountId, CurrentUser user, CancellationToken ct)
    {
        // AsNoTracking + projeksiyon: kilitten önce Account izlenmemeli,
        // yoksa EF kilit sonrası sorguda eski bakiyeyi döndürebilir.
        var ownerId = await db.Accounts.AsNoTracking().Where(a => a.Id == accountId)
            .Select(a => (Guid?)a.CustomerId).FirstOrDefaultAsync(ct);
        // Başkasının hesabı için de 404: hesabın varlığı sızdırılmaz.
        if (ownerId is null || !user.CanAccessCustomer(ownerId.Value)) throw ApiException.NotFound("Hesap");
    }

    private async Task<OperationResult> ExecuteAsync(Command command, CurrentUser user, CancellationToken ct)
    {
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '10s'", ct);

            // Idempotency: aynı kullanıcı aynı anahtarı tekrar gönderirse yeni işlem açılmaz, ilk kayıt döner.
            // Aynı kullanıcı + anahtar ile eşzamanlı gelen istekler burada sıraya girer.
            var lockName = $"{user.UserId}:{command.Key}";
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({lockName}, 0))", ct);

            var existing = await db.Transactions.AsNoTracking()
                .Where(t => t.InitiatedByUserId == user.UserId && t.IdempotencyKey == command.Key)
                .Select(t => new { t.Id, t.RequestHash }).FirstOrDefaultAsync(ct);
            if (existing is not null)
            {
                if (existing.RequestHash != command.Hash)
                    throw ApiException.Conflict("Bu Idempotency-Key daha önce farklı bir istekte kullanılmış.");
                await tx.CommitAsync(ct);
                return new OperationResult(await queries.GetAsync(existing.Id, user, ct), Replayed: true);
            }

            var lockedAccounts = await LockAccountsAsync(command, ct);
            var source = command.SourceId is { } sourceId ? lockedAccounts[sourceId] : null;
            var destination = command.DestinationId is { } destinationId ? lockedAccounts[destinationId] : null;

            var failure = CheckRules(command, source, destination);
            var record = NewRecord(command, user, (source ?? destination)!.Currency, failure);

            // Çift kayıt (double-entry): çıkış Debit, giriş Credit. İkisi birlikte kaydedilir ki muhasebe dengesi bozulmasın.
            if (failure is null)
            {
                if (source is not null)
                {
                    source.Balance -= command.Amount;
                    record.Entries.Add(Entry(source, EntryDirection.Debit, command.Amount));
                }
                if (destination is not null)
                {
                    destination.Balance += command.Amount;
                    record.Entries.Add(Entry(destination, EntryDirection.Credit, command.Amount));
                }
            }

            db.Transactions.Add(record);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new OperationResult(await queries.GetAsync(record.Id, user, ct), Replayed: false);
        }
        catch (Exception ex) when (ex is not ApiException and not OperationCanceledException)
        {
            // "await using" sayesinde transaction bu noktada geri alınmıştır.
            logger.LogError(ex, "{Type} işlemi başarısız oldu", command.Type);
            await TryRecordSystemFailureAsync(command, user);
            throw;
        }
    }

    private async Task<Dictionary<Guid, Account>> LockAccountsAsync(Command command, CancellationToken ct)
    {
        // FOR UPDATE: aynı anda iki işlem aynı hesabı değiştiremesin diye satırı kilitliyoruz (race condition önlemi).
        // A→B ve B→A transferleri aynı sırayla kilitlediği için birbirini beklemede bırakmaz.
        var ids = new[] { command.SourceId, command.DestinationId }
            .Where(id => id.HasValue).Select(id => id!.Value).Distinct().Order().ToList();

        var locked = new Dictionary<Guid, Account>();
        foreach (var id in ids)
        {
            var found = await db.Accounts
                .FromSqlInterpolated($"""SELECT * FROM "Accounts" WHERE "Id" = {id} FOR UPDATE""")
                .ToListAsync(ct);
            locked[id] = found.Single();
        }
        return locked;
    }

    // Kurallar kilit altındaki güncel bakiyeyle kontrol edilir. İhlalde Failed kaydı yazılır, bakiye değişmez.
    private static string? CheckRules(Command command, Account? source, Account? destination)
    {
        if (command.Type == TransactionType.Transfer)
        {
            if (destination is null) return "Alıcı hesap bulunamadı.";
            if (source!.Id == destination.Id) return "Aynı hesaba transfer yapılamaz.";
            if (source.Currency != destination.Currency) return "Farklı para birimleri arasında transfer yapılamaz.";
        }
        if (source is { IsActive: false }) return "Gönderen hesap pasif.";
        if (destination is { IsActive: false }) return "Alıcı hesap pasif.";
        if (source is not null && source.Balance < command.Amount) return "Yetersiz bakiye.";
        return null;
    }

    private static Transaction NewRecord(Command command, CurrentUser user, string currency, string? failure)
    {
        var now = DateTime.UtcNow;
        return new Transaction
        {
            ReferenceNumber = NumberGenerator.TransactionReference(now),
            Type = command.Type,
            Status = failure is null ? TransactionStatus.Completed : TransactionStatus.Failed,
            Amount = command.Amount,
            Currency = currency,
            SourceAccountId = command.SourceId,
            DestinationAccountId = command.DestinationId,
            Description = command.Description,
            FailureReason = failure,
            InitiatedByUserId = user.UserId,
            IdempotencyKey = command.Key,
            RequestHash = command.Hash,
            CreatedAt = now
        };
    }

    private static TransactionEntry Entry(Account account, EntryDirection direction, decimal amount) =>
        new() { AccountId = account.Id, Direction = direction, Amount = amount, BalanceAfter = account.Balance };

    private async Task TryRecordSystemFailureAsync(Command command, CurrentUser user)
    {
        try
        {
            db.ChangeTracker.Clear();
            // Commit sunucuda başarılı olup yanıt kaybolduysa sahte "Failed" kaydı yazma.
            if (await db.Transactions.AnyAsync(t => t.InitiatedByUserId == user.UserId && t.IdempotencyKey == command.Key))
                return;

            var accountId = command.SourceId ?? command.DestinationId;
            var currency = await db.Accounts.AsNoTracking().Where(a => a.Id == accountId)
                .Select(a => a.Currency).FirstAsync();
            var record = NewRecord(command, user, currency, "Sistem hatası nedeniyle işlem tamamlanamadı.");
            // Anahtar boş bırakılır ki istemci aynı anahtarla güvenle tekrar deneyebilsin.
            record.IdempotencyKey = null;
            record.RequestHash = null;
            db.Transactions.Add(record);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Veritabanı erişilemiyorsa neden yalnızca loga yazılabilir.
            logger.LogError(ex, "Başarısız işlem kaydedilemedi");
        }
    }
}
