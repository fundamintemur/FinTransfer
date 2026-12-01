using System.Net;
using System.Text.Json;

namespace FinTransfer.IntegrationTests;

public class OpenApiDocumentTests : IClassFixture<AuthApiFactory>
{
    private readonly AuthApiFactory _factory;

    public OpenApiDocumentTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact(DisplayName = "Entegrasyon: Swagger beş grup")]
    public async Task Swagger_generates_auth_customers_accounts_transactions_and_reports()
    {
        using var client = _factory.CreateClient();
        await AssertGroupAsync(client, "auth", "/api/auth/register", "/api/auth/login");
        await AssertGroupAsync(client, "customers", "/api/customers");
        await AssertGroupAsync(client, "accounts", "/api/accounts");
        await AssertGroupAsync(client, "transactions", "/api/transactions/deposit", "/api/transactions/withdraw", "/api/transactions/transfer");
        await AssertGroupAsync(client, "reports", "/api/reports/summary", "/api/reports/periods", "/api/reports/accounts");
    }

    private static async Task AssertGroupAsync(HttpClient client, string group, params string[] paths)
    {
        var response = await client.GetAsync($"/swagger/{group}/swagger.json");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("3.0.1", document.RootElement.GetProperty("openapi").GetString());
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("info").GetProperty("title").GetString()));
        var published = document.RootElement.GetProperty("paths");
        foreach (var path in paths)
        {
            Assert.True(published.TryGetProperty(path, out _), $"{group} belgesinde {path} yok.");
        }
    }
}
