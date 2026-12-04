using FinTransfer.API.Data;
using FinTransfer.API.DTOs;
using FinTransfer.API.Helpers;
using FinTransfer.API.Models;
using Microsoft.EntityFrameworkCore;

namespace FinTransfer.API.Services;

public class CustomerService(AppDbContext db)
{
    // Müşteri listesi. Normal kullanıcı yalnızca kendini görür; Admin herkesi sayfalı görür.
    public async Task<PagedResponse<CustomerResponse>> ListAsync(int page, int pageSize, CurrentUser user, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 100000);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.Customers.AsNoTracking();
        if (!user.IsAdmin) query = query.Where(c => c.Id == user.CustomerId);

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResponse<CustomerResponse>(items.Select(Map).ToList(), page, pageSize, total);
    }

    public async Task<CustomerResponse> GetAsync(Guid id, CurrentUser user, CancellationToken ct) =>
        Map(await FindAsync(id, user, ct));

    // Yeni müşteri kaydı (uç noktası yalnızca Admin'e açıktır).
    public async Task<CustomerResponse> CreateAsync(CustomerRequest r, CancellationToken ct)
    {
        var customer = new Customer();
        Apply(customer, r);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct); // Aynı e-posta: unique index → 409
        return Map(customer);
    }

    public async Task<CustomerResponse> UpdateAsync(Guid id, CustomerRequest r, CurrentUser user, CancellationToken ct)
    {
        var customer = await FindAsync(id, user, ct);
        Apply(customer, r);
        // Giriş e-postası müşteri e-postasıyla birlikte güncellenir (tek SaveChanges = tek transaction).
        var login = await db.Users.FirstOrDefaultAsync(u => u.CustomerId == id, ct);
        if (login is not null) login.Email = customer.Email;
        await db.SaveChangesAsync(ct);
        return Map(customer);
    }

    public async Task EnsureAccessAsync(Guid id, CurrentUser user, CancellationToken ct) => await FindAsync(id, user, ct);

    private async Task<Customer> FindAsync(Guid id, CurrentUser user, CancellationToken ct)
    {
        if (!user.CanAccessCustomer(id)) throw ApiException.NotFound("Müşteri");
        return await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw ApiException.NotFound("Müşteri");
    }

    private static void Apply(Customer c, CustomerRequest r)
    {
        c.FirstName = r.FirstName.Trim();
        c.LastName = r.LastName.Trim();
        c.Email = r.Email.Trim().ToLowerInvariant();
        c.Phone = string.IsNullOrWhiteSpace(r.Phone) ? null : r.Phone.Trim();
    }

    private static CustomerResponse Map(Customer c) => new(c.Id, c.FirstName, c.LastName, c.Email, c.Phone, c.CreatedAt);
}
