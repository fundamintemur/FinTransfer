using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FinTransfer.Api.Auth;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FinTransfer.IntegrationTests;

public class AuthEndpointTests : IClassFixture<AuthApiFactory>
{
    private readonly AuthApiFactory _factory;

    public AuthEndpointTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Register_login_and_me_keep_the_password_out_of_the_response()
    {
        var email = UniqueEmail();
        const string password = "Test-pass-1";
        using var client = CreateClient();

        var register = await client.PostAsJsonAsync("/api/auth/register", new
        {
            firstName = "Ayşe",
            lastName = "Yılmaz",
            email,
            password,
        });
        var registerBody = await register.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        Assert.DoesNotContain(password, registerBody, StringComparison.Ordinal);
        Assert.DoesNotContain("refreshToken", registerBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PasswordHash", registerBody, StringComparison.Ordinal);
        Assert.NotNull(ReadRefreshCookie(register));

        using var anonymous = CreateClient(handleCookies: false);
        var unauthorized = await anonymous.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Contains("unauthorized", await unauthorized.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var accessToken = ReadAccessToken(registerBody);
        anonymous.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var me = await anonymous.GetAsync("/api/auth/me");
        var meBody = await me.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Contains(email, meBody, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Customer", meBody, StringComparison.Ordinal);
        Assert.DoesNotContain(password, meBody, StringComparison.Ordinal);

        using var loginClient = CreateClient(handleCookies: false);
        var login = await loginClient.PostAsJsonAsync("/api/auth/login", new { email, password = "Test-pass-2" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Contains("invalid_credentials", await login.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Null(ReadRefreshCookie(login));
    }

    [Fact]
    public async Task System_customer_cannot_log_in()
    {
        using var client = CreateClient(handleCookies: false);
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "system@fintransfer.local",
            password = "Test-pass-1",
        });
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("system_login_forbidden", body, StringComparison.Ordinal);
        Assert.DoesNotContain("accessToken", body, StringComparison.OrdinalIgnoreCase);
        Assert.Null(ReadRefreshCookie(response));
    }

    [Fact]
    public async Task Refresh_rotates_the_cookie_and_reuse_revokes_the_family()
    {
        var email = UniqueEmail();
        using var client = CreateClient();
        var register = await client.PostAsJsonAsync("/api/auth/register", new
        {
            firstName = "Berk",
            lastName = "Demir",
            email,
            password = "Test-pass-1",
        });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        var firstRefresh = ReadRefreshCookie(register);
        var firstAccess = ReadAccessToken(await register.Content.ReadAsStringAsync());
        Assert.NotNull(firstRefresh);

        var refresh = await client.PostAsync("/api/auth/refresh", null);
        var refreshBody = await refresh.Content.ReadAsStringAsync();
        var secondRefresh = ReadRefreshCookie(refresh);
        var secondAccess = ReadAccessToken(refreshBody);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        Assert.NotNull(secondRefresh);
        Assert.NotEqual(firstRefresh, secondRefresh);
        Assert.NotEqual(firstAccess, secondAccess);

        using var reuse = CreateClient(handleCookies: false);
        reuse.DefaultRequestHeaders.Add("Cookie", $"{AuthCookies.RefreshCookieName}={firstRefresh}");
        var reused = await reuse.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
        Assert.Contains("refresh_reused", await reused.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var family = CreateClient(handleCookies: false);
        family.DefaultRequestHeaders.Add("Cookie", $"{AuthCookies.RefreshCookieName}={secondRefresh}");
        var revoked = await family.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var email = UniqueEmail();
        using var client = CreateClient();
        var register = await client.PostAsJsonAsync("/api/auth/register", new
        {
            firstName = "Cem",
            lastName = "Ak",
            email,
            password = "Test-pass-1",
        });
        var refreshToken = ReadRefreshCookie(register);
        Assert.NotNull(refreshToken);

        var logout = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        using var again = CreateClient(handleCookies: false);
        again.DefaultRequestHeaders.Add("Cookie", $"{AuthCookies.RefreshCookieName}={refreshToken}");
        var refresh = await again.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    private HttpClient CreateClient(bool handleCookies = true)
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = handleCookies,
            AllowAutoRedirect = false,
        });
        client.DefaultRequestHeaders.Add(AuthCookies.RequestHeaderName, AuthCookies.RequestHeaderValue);
        return client;
    }

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private static string ReadAccessToken(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("accessToken yok.");
    }

    private static string? ReadRefreshCookie(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return null;
        }

        foreach (var value in values)
        {
            var pair = value.Split(';', 2)[0];
            var separator = pair.IndexOf('=');
            if (separator < 0)
            {
                continue;
            }

            if (pair[..separator] == AuthCookies.RefreshCookieName)
            {
                var cookie = pair[(separator + 1)..];
                return string.IsNullOrEmpty(cookie) ? null : cookie;
            }
        }

        return null;
    }
}
