using FinTransfer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace FinTransfer.IntegrationTests;

public sealed class AuthApiFactory : WebApplicationFactory<Program>
{
    public const string ConnectionString =
        "Host=127.0.0.1;Port=5432;Database=fintransfer_test;Username=fintransfer;Password=fintransfer";

    public const string SigningKey = "test-only-fintransfer-signing-key-48-characters";

    public AuthApiFactory()
    {
        EnsureDatabase();
        Environment.SetEnvironmentVariable("Jwt__SigningKey", SigningKey);
        Environment.SetEnvironmentVariable("Jwt__Issuer", "FinTransfer.Tests");
        Environment.SetEnvironmentVariable("Jwt__Audience", "FinTransfer.Tests");
        Environment.SetEnvironmentVariable("ConnectionStrings__Postgres", ConnectionString);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("Jwt:Issuer", "FinTransfer.Tests");
        builder.UseSetting("Jwt:Audience", "FinTransfer.Tests");
        builder.UseSetting("ConnectionStrings:Postgres", ConnectionString);
    }

    private static void EnsureDatabase()
    {
        var admin = new NpgsqlConnectionStringBuilder(AppDbContextFactory.LocalPostgres)
        {
            Database = "postgres",
        };

        using var connection = new NpgsqlConnection(admin.ConnectionString);
        connection.Open();
        using var exists = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = 'fintransfer_test'", connection);
        if (exists.ExecuteScalar() is not null)
        {
            return;
        }

        try
        {
            using var create = new NpgsqlCommand("CREATE DATABASE fintransfer_test", connection);
            create.ExecuteNonQuery();
        }
        catch (PostgresException exception) when (exception.SqlState is "23505" or "42P04")
        {
            // Another test fixture may create the same database at the same time.
        }
    }
}
