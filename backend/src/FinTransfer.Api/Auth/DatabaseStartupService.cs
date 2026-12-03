using FinTransfer.Application.Abstractions;
using FinTransfer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinTransfer.Api.Auth;

public sealed class DatabaseStartupService : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<DatabaseStartupService> _logger;

    public DatabaseStartupService(
        IServiceScopeFactory scopeFactory,
        IHostEnvironment environment,
        ILogger<DatabaseStartupService> logger)
    {
        _scopeFactory = scopeFactory;
        _environment = environment;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var seeder = scope.ServiceProvider.GetService<IDatabaseSeeder>();
        if (seeder is null)
        {
            return;
        }

        if (_environment.IsEnvironment("Testing"))
        {
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await MigrateOnceAsync(database, cancellationToken);
        }

        try
        {
            await seeder.SeedAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Başlangıç (seed) verileri yazılamadı. Trace için loga bakın.");
            throw;
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>
    /// Birkaç test sunucusu aynı anda migrate ederse indeks düşürme yarışır.
    /// Oturum kilidi ikinci sunucuyu birincinin bitirmesini bekletir.
    /// </summary>
    private static async Task MigrateOnceAsync(AppDbContext database, CancellationToken cancellationToken)
    {
        var connectionString = database.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Test veritabanının bağlantı dizesi yok.");
        await using var gate = new NpgsqlConnection(connectionString);
        await gate.OpenAsync(cancellationToken);
        await using (var acquire = new NpgsqlCommand("SELECT pg_advisory_lock(510623)", gate))
        {
            await acquire.ExecuteNonQueryAsync(cancellationToken);
        }

        try
        {
            await database.Database.MigrateAsync(cancellationToken);
        }
        finally
        {
            await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(510623)", gate);
            await release.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }
}
