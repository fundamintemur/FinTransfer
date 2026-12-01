using System.Net;

namespace FinTransfer.IntegrationTests;

public class HealthEndpointTests : IClassFixture<AuthApiFactory>
{
    private readonly HttpClient _client;

    public HealthEndpointTests(AuthApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Get_health_returns_healthy()
    {
        var response = await _client.GetAsync("/health");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Healthy", body, StringComparison.Ordinal);
    }
}
