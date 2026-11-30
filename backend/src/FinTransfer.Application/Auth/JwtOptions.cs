namespace FinTransfer.Application.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public const int MinimumSigningKeyLength = 32;

    public string Issuer { get; set; } = "FinTransfer";

    public string Audience { get; set; } = "FinTransfer.Client";

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;

    public string? SigningKey { get; set; }
}
