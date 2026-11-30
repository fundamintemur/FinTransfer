namespace FinTransfer.Api.Auth;

public static class AuthCookies
{
    public const string RefreshCookieName = "fintransfer_refresh";

    public const string RequestHeaderName = "X-FinTransfer-Request";

    public const string RequestHeaderValue = "1";

    public static CookieOptions Create(DateTimeOffset expiresAt, bool secure)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Path = "/api/auth",
            Expires = expiresAt.UtcDateTime,
            IsEssential = true,
        };
    }

    public static CookieOptions Clear(bool secure)
    {
        return Create(DateTimeOffset.UnixEpoch, secure);
    }
}
