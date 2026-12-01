using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Access;
using FinTransfer.Application.Accounts;
using FinTransfer.Application.Auth;
using FinTransfer.Application.Customers;
using FinTransfer.Domain;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.Accounts;
using FinTransfer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FinTransfer.Infrastructure.Customers;

public sealed class CustomerService : ICustomerService
{
    private readonly AppDbContext _database;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasher _passwords;
    private readonly TimeProvider _time;
    private readonly ILogger<CustomerService> _logger;

    public CustomerService(
        AppDbContext database,
        ICurrentUser currentUser,
        IPasswordHasher passwords,
        TimeProvider time,
        ILogger<CustomerService> logger)
    {
        _database = database;
        _currentUser = currentUser;
        _passwords = passwords;
        _time = time;
        _logger = logger;
    }

    public async Task<CustomerResponse> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken)
    {
        EnsureBackOffice();
        var email = Customer.NormalizeEmail(request.Email);
        if (email == Customer.SystemEmail)
        {
            throw new AppException("email_reserved", "Bu e-posta kullanılamaz.");
        }

        var customer = Customer.Open(
            request.FirstName,
            request.LastName,
            email,
            _passwords.Hash(request.Password),
            CustomerRole.Customer,
            _time.GetUtcNow());
        _database.Customers.Add(customer);

        try
        {
            await _database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new AppException("email_taken", "Bu e-posta ile kayıt zaten var.");
        }

        _logger.LogInformation("Müşteri oluşturuldu. CustomerId: {CustomerId}", customer.Id);
        return ToResponse(customer);
    }

    public async Task<CustomerResponse> UpdateAsync(Guid customerId, UpdateCustomerRequest request, CancellationToken cancellationToken)
    {
        var actorId = RequireActor();
        if (!IsBackOffice && request.IsActive is not null)
        {
            throw new AppException("forbidden", "Müşteri durumunu yalnızca operasyon değiştirebilir.");
        }

        var customer = await FindVisibleCustomerAsync(customerId, actorId, cancellationToken);
        customer.Rename(request.FirstName, request.LastName);
        if (request.IsActive == false)
        {
            customer.Deactivate();
        }
        else if (request.IsActive == true)
        {
            customer.Activate();
        }

        await _database.SaveChangesAsync(cancellationToken);
        return ToResponse(customer);
    }

    public async Task<IReadOnlyList<CustomerResponse>> ListAsync(CancellationToken cancellationToken)
    {
        EnsureBackOffice();
        var rows = await _database.Customers
            .AsNoTracking()
            .Where(customer => customer.Role != CustomerRole.System)
            .OrderBy(customer => customer.CreatedAt)
            .Select(customer => new
            {
                customer.Id,
                customer.FirstName,
                customer.LastName,
                customer.Email,
                customer.Role,
                customer.IsActive,
                customer.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        return rows.Select(row => new CustomerResponse(
            row.Id,
            row.FirstName,
            row.LastName,
            row.Email,
            row.Role.ToString(),
            row.IsActive,
            row.CreatedAt)).ToArray();
    }

    public async Task<CustomerResponse> GetAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var customer = await FindVisibleCustomerAsync(customerId, RequireActor(), cancellationToken);
        return ToResponse(customer);
    }

    public async Task<IReadOnlyList<AccountResponse>> ListAccountsAsync(Guid customerId, CancellationToken cancellationToken)
    {
        await FindVisibleCustomerAsync(customerId, RequireActor(), cancellationToken);
        var rows = await _database.Accounts
            .AsNoTracking()
            .Where(account => account.CustomerId == customerId && account.Type == AccountType.CustomerLiability)
            .OrderBy(account => account.CreatedAt)
            .ToListAsync(cancellationToken);

        return rows.Select(AccountMapper.ToResponse).ToArray();
    }

    private async Task<Customer> FindVisibleCustomerAsync(Guid customerId, Guid actorId, CancellationToken cancellationToken)
    {
        var customer = await _database.Customers.SingleOrDefaultAsync(item => item.Id == customerId, cancellationToken);
        if (customer is null)
        {
            throw new AppException("customer_not_found", "Müşteri bulunamadı.");
        }

        ResourceAccess.EnsureCustomerVisible(IsBackOffice, actorId, customer);
        return customer;
    }

    private Guid RequireActor()
    {
        if (_currentUser.CustomerId is not Guid customerId)
        {
            throw new AppException("unauthorized", "Oturum bulunamadı.");
        }

        return customerId;
    }

    private void EnsureBackOffice()
    {
        if (!IsBackOffice)
        {
            throw new AppException("forbidden", "Müşteri listesini yalnızca operasyon görebilir.");
        }
    }

    private bool IsBackOffice =>
        string.Equals(_currentUser.Role, nameof(CustomerRole.BackOffice), StringComparison.Ordinal);

    private static CustomerResponse ToResponse(Customer customer)
    {
        return new CustomerResponse(
            customer.Id,
            customer.FirstName,
            customer.LastName,
            customer.Email,
            customer.Role.ToString(),
            customer.IsActive,
            customer.CreatedAt);
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgres
            && postgres.SqlState == PostgresErrorCodes.UniqueViolation;
    }

}
