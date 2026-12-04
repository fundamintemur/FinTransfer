using FinTransfer.API.Data;
using FinTransfer.API.DTOs;
using FinTransfer.API.Helpers;
using FinTransfer.API.Models;
using Microsoft.EntityFrameworkCore;

namespace FinTransfer.API.Services;

public class AccountService(AppDbContext db)
{
    // Müşteri yalnız kendi hesaplarını, Admin tüm hesapları görür.
    public async Task<List<AccountResponse>> ListAsync(Guid? customerId, CurrentUser user, CancellationToken ct)
    {
        var query = db.Accounts.AsNoTracking().Include(a => a.Customer).AsQueryable();
        if (!user.IsAdmin) query = query.Where(a => a.CustomerId == user.CustomerId);
        if (customerId is { } id) query = query.Where(a => a.CustomerId == id);
        var items = await query.OrderBy(a => a.CreatedAt).ToListAsync(ct);
        return items.Select(Map).ToList();
    }

    public async Task<AccountResponse> GetAsync(Guid id, CurrentUser user, CancellationToken ct)
    {
        var account = await db.Accounts.AsNoTracking().Include(a => a.Customer).FirstOrDefaultAsync(a => a.Id == id, ct);
        if (account is null || !user.CanAccessCustomer(account.CustomerId)) throw ApiException.NotFound("Hesap");
        return Map(account);
    }

    // Yeni hesap sıfır bakiyeyle açılır; 16 haneli benzersiz hesap numarası üretilir.
    public async Task<AccountResponse> CreateAsync(CreateAccountRequest r, CurrentUser user, CancellationToken ct)
    {
        var customerId = r.CustomerId ?? user.CustomerId
            ?? throw ApiException.BadRequest("customerId zorunludur.");
        if (!user.CanAccessCustomer(customerId) ||
            !await db.Customers.AnyAsync(c => c.Id == customerId, ct))
            throw ApiException.NotFound("Müşteri");

        var currency = r.Currency.ToUpperInvariant();
        if (!MoneyRules.Currencies.Contains(currency))
            throw ApiException.BadRequest($"Desteklenen para birimleri: {string.Join(", ", MoneyRules.Currencies)}");

        var account = new Account
        {
            CustomerId = customerId,
            Currency = currency,
            AccountNumber = NumberGenerator.AccountNumber()
        };
        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);
        return await GetAsync(account.Id, user, ct);
    }

    // Admin hesabı pasife alır veya tekrar aktifleştirir. Pasif hesapta para hareketi yapılamaz.
    public async Task<AccountResponse> SetStatusAsync(Guid id, bool isActive, CurrentUser user, CancellationToken ct)
    {
        // Yalnızca IsActive sütunu güncellenir. Böylece eşzamanlı bir transferin
        // yazdığı bakiye, burada okunmuş eski bir değerle ezilemez.
        var affected = await db.Accounts.Where(a => a.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsActive, isActive), ct);
        if (affected == 0) throw ApiException.NotFound("Hesap");
        return await GetAsync(id, user, ct);
    }

    private static AccountResponse Map(Account a) => new(a.Id, a.AccountNumber, a.CustomerId,
        $"{a.Customer!.FirstName} {a.Customer.LastName}", a.Currency, a.Balance, a.IsActive, a.CreatedAt);
}
