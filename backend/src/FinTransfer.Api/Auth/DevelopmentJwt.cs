namespace FinTransfer.Api.Auth;

/// <summary>
/// Yalnızca Development ortamında, Jwt:SigningKey boşsa kullanılır.
/// Üretimde Jwt__SigningKey zorunludur. Bu değer appsettings dosyasına yazılmaz.
/// </summary>
public static class DevelopmentJwt
{
    public const string SigningKey = "dev-only-fintransfer-signing-key-32b";
}
