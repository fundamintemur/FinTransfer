using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FinTransfer.Application.Abstractions;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace FinTransfer.IntegrationTests;

public class CustomerAccountEndpointTests : IClassFixture<AuthApiFactory>
{
    private readonly AuthApiFactory _factory;

    public CustomerAccountEndpointTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Customer_opens_two_accounts_reads_balance_and_changes_status()
    {
        using var client = await RegisterClientAsync("Ada", "Hesap");

        var first = await client.PostAsJsonAsync("/api/accounts", new { name = "Vadesiz" });
        var second = await client.PostAsJsonAsync("/api/accounts", new { name = "Birikim" });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        var firstBody = await ReadAsync(first);
        var secondBody = await ReadAsync(second);
        var firstNumber = firstBody.GetProperty("accountNumber").GetString();
        var secondNumber = secondBody.GetProperty("accountNumber").GetString();
        var accountId = firstBody.GetProperty("id").GetGuid();

        Assert.StartsWith("FT-", firstNumber, StringComparison.Ordinal);
        Assert.StartsWith("FT-", secondNumber, StringComparison.Ordinal);
        Assert.NotEqual(firstNumber, secondNumber);
        Assert.Equal("0.00", firstBody.GetProperty("balance").GetString());
        Assert.Equal("TRY", firstBody.GetProperty("currency").GetString());
        Assert.False(firstBody.TryGetProperty("passwordHash", out _));

        var list = await ReadAsync(await client.GetAsync("/api/accounts"));
        Assert.Equal(2, list.GetArrayLength());

        var balance = await ReadAsync(await client.GetAsync($"/api/accounts/{accountId}/balance"));
        Assert.Equal("0.00", balance.GetProperty("balance").GetString());
        Assert.Equal("TRY", balance.GetProperty("currency").GetString());

        var passive = await ReadAsync(await client.PatchAsJsonAsync(
            $"/api/accounts/{accountId}/status",
            new { status = "Passive" }));
        Assert.Equal("Passive", passive.GetProperty("status").GetString());
        Assert.Equal("0.00", passive.GetProperty("balance").GetString());

        var active = await ReadAsync(await client.PatchAsJsonAsync(
            $"/api/accounts/{accountId}/status",
            new { status = "Active" }));
        Assert.Equal("Active", active.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Customer_cannot_read_or_change_another_customers_account()
    {
        using var owner = await RegisterClientAsync("Ayşe", "Yılmaz");
        var created = await ReadAsync(await owner.PostAsJsonAsync("/api/accounts", new { name = "Vadesiz" }));
        var accountId = created.GetProperty("id").GetGuid();
        var accountNumber = created.GetProperty("accountNumber").GetString()!;
        var ownerId = created.GetProperty("customerId").GetGuid();

        using var stranger = await RegisterClientAsync("Berk", "Demir");
        var detail = await stranger.GetAsync($"/api/accounts/{accountId}");
        var detailBody = await detail.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Forbidden, detail.StatusCode);
        Assert.Contains("forbidden", detailBody, StringComparison.Ordinal);
        Assert.DoesNotContain(accountNumber, detailBody, StringComparison.Ordinal);
        Assert.DoesNotContain("balance", detailBody, StringComparison.OrdinalIgnoreCase);

        var balance = await stranger.GetAsync($"/api/accounts/{accountId}/balance");
        Assert.Equal(HttpStatusCode.Forbidden, balance.StatusCode);

        var status = await stranger.PatchAsJsonAsync($"/api/accounts/{accountId}/status", new { status = "Passive" });
        Assert.Equal(HttpStatusCode.Forbidden, status.StatusCode);

        var profile = await stranger.GetAsync($"/api/customers/{ownerId}");
        Assert.Equal(HttpStatusCode.Forbidden, profile.StatusCode);
        Assert.DoesNotContain("passwordHash", await profile.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        var accounts = await stranger.GetAsync($"/api/customers/{ownerId}/accounts");
        Assert.Equal(HttpStatusCode.Forbidden, accounts.StatusCode);

        var ownList = await ReadAsync(await stranger.GetAsync("/api/accounts"));
        Assert.Equal(0, ownList.GetArrayLength());
    }

    [Fact]
    public async Task BackOffice_manages_customers_without_exposing_the_system_vault()
    {
        var backOfficeToken = await CreateBackOfficeTokenAsync();
        using var backOffice = Client(backOfficeToken);

        var anonymous = await _factory.CreateClient().GetAsync("/api/customers");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var customer = await RegisterClientAsync("Cem", "Ak");
        var denied = await customer.GetAsync("/api/customers");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var createDenied = await customer.PostAsJsonAsync("/api/customers", new
        {
            firstName = "Yeni",
            lastName = "Kişi",
            email = UniqueEmail(),
            password = "Test-pass-1",
        });
        Assert.Equal(HttpStatusCode.Forbidden, createDenied.StatusCode);

        var email = UniqueEmail();
        var created = await backOffice.PostAsJsonAsync("/api/customers", new
        {
            firstName = "Deniz",
            lastName = "Kaya",
            email,
            password = "Test-pass-1",
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", createdBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Test-pass-1", createdBody, StringComparison.Ordinal);
        Assert.DoesNotContain("AQAAAA", createdBody, StringComparison.Ordinal);
        var customerId = (await ReadAsync(created)).GetProperty("id").GetGuid();

        var updated = await ReadAsync(await backOffice.PutAsJsonAsync($"/api/customers/{customerId}", new
        {
            firstName = "Deniz",
            lastName = "Yıldız",
            isActive = true,
        }));
        Assert.Equal("Yıldız", updated.GetProperty("lastName").GetString());

        var listBody = await (await backOffice.GetAsync("/api/customers")).Content.ReadAsStringAsync();
        Assert.Contains(email, listBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("system@fintransfer.local", listBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passwordHash", listBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("AQAAAA", listBody, StringComparison.Ordinal);

        var firstAccount = await ReadAsync(await backOffice.PostAsJsonAsync("/api/accounts", new
        {
            name = "Vadesiz",
            customerId,
        }));
        var secondAccount = await ReadAsync(await backOffice.PostAsJsonAsync("/api/accounts", new
        {
            name = "Birikim",
            customerId,
        }));
        Assert.NotEqual(
            firstAccount.GetProperty("accountNumber").GetString(),
            secondAccount.GetProperty("accountNumber").GetString());

        var customerAccounts = await ReadAsync(await backOffice.GetAsync($"/api/customers/{customerId}/accounts"));
        Assert.Equal(2, customerAccounts.GetArrayLength());

        var officeAccounts = await (await backOffice.GetAsync("/api/accounts")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("SystemCash", officeAccounts, StringComparison.Ordinal);
        Assert.DoesNotContain("FT-CASH000001", officeAccounts, StringComparison.Ordinal);

        var cashId = await FindCashAccountIdAsync();
        var hidden = await customer.GetAsync($"/api/accounts/{cashId}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);

        var inspected = await backOffice.GetAsync($"/api/accounts/{cashId}");
        Assert.Equal(HttpStatusCode.OK, inspected.StatusCode);

        var protect = await backOffice.PatchAsJsonAsync($"/api/accounts/{cashId}/status", new { status = "Passive" });
        var protectBody = await protect.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Conflict, protect.StatusCode);
        Assert.Contains("system_account_protected", protectBody, StringComparison.Ordinal);
    }

    private async Task<HttpClient> RegisterClientAsync(string firstName, string lastName)
    {
        var email = UniqueEmail();
        using var anonymous = _factory.CreateClient();
        var response = await anonymous.PostAsJsonAsync("/api/auth/register", new
        {
            firstName,
            lastName,
            email,
            password = "Test-pass-1",
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var token = (await ReadAsync(response)).GetProperty("accessToken").GetString();
        return Client(token!);
    }

    private HttpClient Client(string accessToken)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private async Task<string> CreateBackOfficeTokenAsync()
    {
        var email = UniqueEmail();
        const string password = "Test-pass-1";
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        database.Customers.Add(Customer.Open(
            "Operasyon",
            "Test",
            email,
            passwords.Hash(password),
            CustomerRole.BackOffice,
            time.GetUtcNow()));
        await database.SaveChangesAsync();

        using var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (await ReadAsync(login)).GetProperty("accessToken").GetString()!;
    }

    private async Task<Guid> FindCashAccountIdAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var account = database.Accounts.Single(item => item.AccountNumber == "FT-CASH000001");
        return account.Id;
    }

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, json);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
