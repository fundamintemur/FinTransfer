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

    // Para yatırma: seçilen hesabın bakiyesi artar. Deftere Credit (alacak) satırı yazılır.
    public Task<OperationResult> DepositAsync(MoneyRequest r, string? key, CurrentUser user, CancellationToken ct) =>
        SingleAccountAsync(TransactionType.Deposit, r, key, user, ct);

    // Para çekme: bakiyeden düşer (Debit). Yetersiz bakiyede işlem Failed kaydedilir, bakiye değişmez.
    public Task<OperationResult> WithdrawAsync(MoneyRequest r, string? key, CurrentUser user, CancellationToken ct) =>
        SingleAccountAsync(TransactionType.Withdraw, r, key, user, ct);

    private async Task<OperationResult> SingleAccountAsync(TransactionType type, MoneyRequest r, string? key,
        CurrentUser user, CancellationToken ct)
    {
        var (amount, validKey, description) = Validate(r.Amount, key, r.Description);
        var accountId = r.AccountId!.Value;
        await EnsureOwnsAccountAsync(accountId, user, ct);

        var isDeposit = type == TransactionType.Deposit;
        var command = new Command(type, isDeposit ? null : accountId, isDeposit ? accountId : null, amount,
            description, validKey, RequestHasher.Hash(type.ToString(), accountId, null, amount, description));
        return await ExecuteAsync(command, user, ct);
    }

    // Para transferi: gönderen hesaptan düşer, alıcı hesaba ekler. İkisi aynı transaction içinde yapılır; biri hata verirse hiçbiri kaydedilmez.
    public async Task<OperationResult> TransferAsync(TransferRequest r, string? key, CurrentUser user, CancellationToken ct)
    {
        var (amount, validKey, description) = Validate(r.Amount, key, r.Description);
        var sourceId = r.SourceAccountId!.Value;
        await EnsureOwnsAccountAsync(sourceId, user, ct);

        // Hedef yoksa da işlem "Failed" olarak kaydedilir.
        var destinationId = await db.Accounts.AsNoTracking()
            .Where(a => a.AccountNumber == r.DestinationAccountNumber)
            .Select(a => (Guid?)a.Id).FirstOrDefaultAsync(ct);

        var command = new Command(TransactionType.Transfer, sourceId, destinationId, amount, description, validKey,
            RequestHasher.Hash("Transfer", sourceId, r.DestinationAccountNumber, amount, description));
        return await ExecuteAsync(command, user, ct);
    }

    // Doğrulama: tutar sıfırdan büyük ve en fazla 2 ondalık olmalı; Idempotency-Key başlığı zorunludur.
    private static (decimal, string, string?) Validate(decimal? amount, string? key, string? description)
    {
        var error = MoneyRules.ValidateAmount(amount ?? 0);
        if (error is not null) throw ApiException.BadRequest(error);
        key = key?.Trim();
        if (string.IsNullOrEmpty(key) || key.Length > 100)
            throw ApiException.BadRequest("Idempotency-Key başlığı zorunludur (en fazla 100 karakter).");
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

    private async Task<OperationResult> ExecuteAsync(Command cmd, CurrentUser user, CancellationToken ct)
    {
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '10s'", ct);

            // Idempotency: aynı kullanıcı aynı anahtarı tekrar gönderirse yeni işlem açılmaz, ilk kayıt döner.
            // Aynı kullanıcı + anahtar ile eşzamanlı gelen istekler burada sıraya girer.
            var lockName = $"{user.UserId}:{cmd.Key}";
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({lockName}, 0))", ct);

            var existing = await db.Transactions.AsNoTracking()
                .Where(t => t.InitiatedByUserId == user.UserId && t.IdempotencyKey == cmd.Key)
                .Select(t => new { t.Id, t.RequestHash }).FirstOrDefaultAsync(ct);
            if (existing is not null)
            {
                if (existing.RequestHash != cmd.Hash)
                    throw ApiException.Conflict("Bu Idempotency-Key farklı bir istek için kullanılmış.");
                await tx.CommitAsync(ct);
                return new OperationResult(await queries.GetAsync(existing.Id, user, ct), Replayed: true);
            }

            var accounts = await LockAccountsAsync(cmd, ct);
            var source = cmd.SourceId is { } s ? accounts[s] : null;
            var destination = cmd.DestinationId is { } d ? accounts[d] : null;

            var failure = CheckRules(cmd, source, destination);
            var record = NewRecord(cmd, user, (source ?? destination)!.Currency, failure);

            // Çift kayıt (double-entry): çıkış Debit, giriş Credit. İkisi birlikte kaydedilir ki muhasebe dengesi bozulmasın.
            if (failure is null)
            {
                if (source is not null)
                {
                    source.Balance -= cmd.Amount;
                    record.Entries.Add(Entry(source, EntryDirection.Debit, cmd.Amount));
                }
                if (destination is not null)
                {
                    destination.Balance += cmd.Amount;
                    record.Entries.Add(Entry(destination, EntryDirection.Credit, cmd.Amount));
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
            logger.LogError(ex, "{Type} işlemi başarısız oldu", cmd.Type);
            await TryRecordSystemFailureAsync(cmd, user);
            throw;
        }
    }

    private async Task<Dictionary<Guid, Account>> LockAccountsAsync(Command cmd, CancellationToken ct)
    {
        // FOR UPDATE: aynı anda iki işlem aynı hesabı değiştiremesin diye satırı kilitliyoruz (race condition önlemi).
        // A→B ve B→A transferleri aynı sırayla kilitlediği için birbirini beklemede bırakmaz.
        var ids = new[] { cmd.SourceId, cmd.DestinationId }
            .Where(id => id.HasValue).Select(id => id!.Value).Distinct().Order().ToList();

        var result = new Dictionary<Guid, Account>();
        foreach (var id in ids)
        {
            var rows = await db.Accounts
                .FromSqlInterpolated($"""SELECT * FROM "Accounts" WHERE "Id" = {id} FOR UPDATE""")
                .ToListAsync(ct);
            result[id] = rows.Single();
        }
        return result;
    }

    // Kurallar kilit altındaki güncel bakiyeyle kontrol edilir. İhlalde Failed kaydı yazılır, bakiye değişmez.
    private static string? CheckRules(Command cmd, Account? source, Account? destination)
    {
        if (cmd.Type == TransactionType.Transfer)
        {
            if (destination is null) return "Alıcı hesap bulunamadı.";
            if (source!.Id == destination.Id) return "Aynı hesaba transfer yapılamaz.";
            if (source.Currency != destination.Currency) return "Farklı para birimleri arasında transfer yapılamaz.";
        }
        if (source is { IsActive: false }) return "Gönderen hesap pasif.";
        if (destination is { IsActive: false }) return "Alıcı hesap pasif.";
        if (source is not null && source.Balance < cmd.Amount) return "Yetersiz bakiye.";
        return null;
    }

    private static Transaction NewRecord(Command cmd, CurrentUser user, string currency, string? failure)
    {
        var now = DateTime.UtcNow;
        return new Transaction
        {
            ReferenceNumber = NumberGenerator.TransactionReference(now),
            Type = cmd.Type,
            Status = failure is null ? TransactionStatus.Completed : TransactionStatus.Failed,
            Amount = cmd.Amount,
            Currency = currency,
            SourceAccountId = cmd.SourceId,
            DestinationAccountId = cmd.DestinationId,
            Description = cmd.Description,
            FailureReason = failure,
            InitiatedByUserId = user.UserId,
            IdempotencyKey = cmd.Key,
            RequestHash = cmd.Hash,
            CreatedAt = now
        };
    }

    private static TransactionEntry Entry(Account account, EntryDirection direction, decimal amount) =>
        new() { AccountId = account.Id, Direction = direction, Amount = amount, BalanceAfter = account.Balance };

    private async Task TryRecordSystemFailureAsync(Command cmd, CurrentUser user)
    {
        try
        {
            db.ChangeTracker.Clear();
            // Commit sunucuda başarılı olup yanıt kaybolduysa sahte "Failed" kaydı yazma.
            if (await db.Transactions.AnyAsync(t => t.InitiatedByUserId == user.UserId && t.IdempotencyKey == cmd.Key))
                return;

            var accountId = cmd.SourceId ?? cmd.DestinationId;
            var currency = await db.Accounts.AsNoTracking().Where(a => a.Id == accountId)
                .Select(a => a.Currency).FirstAsync();
            var record = NewRecord(cmd, user, currency, "Sistem hatası nedeniyle işlem tamamlanamadı.");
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
