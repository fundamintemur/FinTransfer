using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Auth;
using FinTransfer.Infrastructure.Accounts;
using FinTransfer.Infrastructure.Auth;
using FinTransfer.Infrastructure.Customers;
using FinTransfer.Infrastructure.History;
using FinTransfer.Infrastructure.Persistence;
using FinTransfer.Infrastructure.Reports;
using FinTransfer.Infrastructure.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinTransfer.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Bağlantı dizesi varsa DbContext kaydedilir. Migrate çağrılmaz.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton(TimeProvider.System);
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IRefreshTokenFactory, RefreshTokenFactory>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        var connectionString = configuration.GetConnectionString("Postgres");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return services;
        }

        services.AddDbContext<AppDbContext>((provider, options) =>
        {
            options.UseNpgsql(connectionString);
            options.AddInterceptors(provider.GetServices<DbCommandInterceptor>());
        });
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<ITransactionService, TransactionService>();
        services.AddScoped<HistoryService>();
        services.AddScoped<IHistoryService>(provider => provider.GetRequiredService<HistoryService>());
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IDatabaseSeeder, DatabaseSeeder>();
        return services;
    }
}
