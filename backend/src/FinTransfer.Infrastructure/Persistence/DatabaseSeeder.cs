using FinTransfer.Application.Abstractions;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FinTransfer.Infrastructure.Persistence;

public sealed class DatabaseSeeder : IDatabaseSeeder
{
    private readonly AppDbContext _database;
    private readonly IPasswordHasher _passwords;
    private readonly IHostEnvironment _environment;
    private readonly TimeProvider _time;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(
        AppDbContext database,
        IPasswordHasher passwords,
        IHostEnvironment environment,
        TimeProvider time,
        ILogger<DatabaseSeeder> logger)
    {
        _database = database;
        _passwords = passwords;
        _environment = environment;
        _time = time;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var system = await EnsureSystemCustomerAsync(now, cancellationToken);
        await EnsureCashAccountAsync(system, now, cancellationToken);

        if (_environment.IsDevelopment())
        {
            await EnsureDevUserAsync(
                DevSeed.CustomerEmail,
                DevSeed.CustomerPassword,
                "Geliştirme",
                "Müşteri",
                CustomerRole.Customer,
                now,
                cancellationToken);
            await EnsureDevUserAsync(
                DevSeed.BackOfficeEmail,
                DevSeed.BackOfficePassword,
                "Geliştirme",
                "Operasyon",
                CustomerRole.BackOffice,
                now,
                cancellationToken);
        }
    }

    private async Task<Customer> EnsureSystemCustomerAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var existing = await _database.Customers
            .SingleOrDefaultAsync(customer => customer.Email == Customer.SystemEmail, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var system = Customer.OpenSystem(now);
        _database.Customers.Add(system);
        try
        {
            await _database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            _database.ChangeTracker.Clear();
            return await _database.Customers.SingleAsync(customer => customer.Email == Customer.SystemEmail, cancellationToken);
        }

        _logger.LogInformation("Sistem kasası müşterisi hazır.");
        return system;
    }

    private async Task EnsureCashAccountAsync(Customer system, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var exists = await _database.Accounts.AnyAsync(
            account => account.AccountNumber == DevSeed.CashAccountNumber,
            cancellationToken);
        if (exists)
        {
            return;
        }

        _database.Accounts.Add(Account.Open(
            system.Id,
            DevSeed.CashAccountNumber,
            "Kasa",
            AccountType.SystemCash,
            now));

        try
        {
            await _database.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Sistem kasa hesabı hazır.");
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            _database.ChangeTracker.Clear();
        }
    }

    private async Task EnsureDevUserAsync(
        string email,
        string password,
        string firstName,
        string lastName,
        CustomerRole role,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var normalized = Customer.NormalizeEmail(email);
        if (await _database.Customers.AnyAsync(customer => customer.Email == normalized, cancellationToken))
        {
            return;
        }

        var customer = Customer.Open(firstName, lastName, normalized, _passwords.Hash(password), role, now);
        _database.Customers.Add(customer);
        try
        {
            await _database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            _database.ChangeTracker.Clear();
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgres && postgres.SqlState == PostgresErrorCodes.UniqueViolation;
    }
}
