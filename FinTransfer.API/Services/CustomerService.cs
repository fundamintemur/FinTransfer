using FinTransfer.API.Data;
using FinTransfer.API.DTOs;
using FinTransfer.API.Helpers;
using FinTransfer.API.Models;
using Microsoft.EntityFrameworkCore;

namespace FinTransfer.API.Services;

public class CustomerService(AppDbContext db)
{
    public async Task<PagedResponse<CustomerResponse>> ListAsync(int page, int pageSize, CurrentUser user, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 100000);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.Customers.AsNoTracking();
        if (!user.IsAdmin) query = query.Where(c => c.Id == user.CustomerId);

        var total = await query.CountAsync(ct);
        var pageOfCustomers = await query.OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResponse<CustomerResponse>(pageOfCustomers.Select(Map).ToList(), page, pageSize, total);
    }

    public async Task<CustomerResponse> GetAsync(Guid id, CurrentUser user, CancellationToken ct) =>
        Map(await FindAsync(id, user, ct));

    public async Task<CustomerResponse> CreateAsync(CustomerRequest customerRequest, CancellationToken ct)
    {
        var customer = new Customer();
        Apply(customer, customerRequest);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct); // Aynı e-posta: unique index → 409
        return Map(customer);
    }

    public async Task<CustomerResponse> UpdateAsync(Guid id, CustomerRequest customerRequest, CurrentUser user, CancellationToken ct)
    {
        var customer = await FindAsync(id, user, ct);
        Apply(customer, customerRequest);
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

    private static void Apply(Customer customer, CustomerRequest customerRequest)
    {
        customer.FirstName = customerRequest.FirstName.Trim();
        customer.LastName = customerRequest.LastName.Trim();
        customer.Email = customerRequest.Email.Trim().ToLowerInvariant();
        customer.Phone = string.IsNullOrWhiteSpace(customerRequest.Phone) ? null : customerRequest.Phone.Trim();
    }

    private static CustomerResponse Map(Customer customer) => new(customer.Id, customer.FirstName, customer.LastName,
        customer.Email, customer.Phone, customer.CreatedAt);
}
