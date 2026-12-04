using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FinTransfer.API.Data;
using FinTransfer.API.DTOs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FinTransfer.Tests.Integration;

/// <summary>
/// Gerçek PostgreSQL kullanır: kilitler ve trigger'lar bellek içi sağlayıcıda test edilemez.
/// Her çalıştırmada geçici bir veritabanı oluşturur ve sonunda siler.
/// </summary>
public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    private readonly string _adminPassword = "T1-" + Guid.NewGuid().ToString("N");
    private readonly string _connection;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public ApiFixture()
    {
        var baseConnection = Environment.GetEnvironmentVariable("TEST_DB_CONNECTION")
            ?? throw new InvalidOperationException(
                "TEST_DB_CONNECTION tanımlayın. Örn: Host=localhost;Port=5432;Username=postgres;Password=...");
        _connection = $"{baseConnection.TrimEnd(';')};Database=fts_test_{Guid.NewGuid():N}";
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _connection);
        builder.UseSetting("Jwt:Key", Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"));
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Admin:Email", AdminEmail);
        builder.UseSetting("Admin:Password", _adminPassword);
        builder.UseSetting("RateLimit:AuthPerMinute", "10000");
    }

    public Task InitializeAsync()
    {
        _ = Server; // uygulamayı başlatır, migration'ları uygular
        return Task.CompletedTask;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        using (var scope = Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync();
        await DisposeAsync();
    }

    public async Task<HttpClient> CustomerClientAsync()
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            firstName = "Test", lastName = "Kullanıcı",
            email = $"{Guid.NewGuid():N}@test.local", password = "Parola123!"
        });
        return await AuthorizeAsync(client, response);
    }

    public async Task<HttpClient> AdminClientAsync()
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = AdminEmail, password = _adminPassword });
        return await AuthorizeAsync(client, response);
    }

    private static async Task<HttpClient> AuthorizeAsync(HttpClient client, HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }
}

public static class ClientExtensions
{
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(ApiFixture.Json))!;

    public static async Task<T> GetAsync<T>(this HttpClient client, string url, bool ensureSuccess)
    {
        var response = await client.GetAsync(url);
        if (ensureSuccess) response.EnsureSuccessStatusCode();
        return await response.ReadAsync<T>();
    }

    public static async Task<AccountResponse> OpenAccountAsync(this HttpClient client, string currency = "TRY")
    {
        var response = await client.PostAsJsonAsync("/api/accounts", new { currency });
        response.EnsureSuccessStatusCode();
        return await response.ReadAsync<AccountResponse>();
    }

    public static Task<HttpResponseMessage> MoneyAsync(this HttpClient client, string operation, object body, string? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/transactions/{operation}")
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString());
        return client.SendAsync(request);
    }

    public static async Task FundAsync(this HttpClient client, Guid accountId, decimal amount) =>
        (await client.MoneyAsync("deposit", new { accountId, amount })).EnsureSuccessStatusCode();

    public static async Task<decimal> BalanceAsync(this HttpClient client, Guid accountId) =>
        (await client.GetAsync<BalanceResponse>($"/api/accounts/{accountId}/balance", true)).Balance;
}
