using System.Text;

namespace FinTransfer.API.Services;

// JWT imza anahtarı ve süresi. Key en az 32 karakter olmalıdır; kısa anahtar token'ı güvenli kılmaz.
public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "FinTransfer.API";
    public string Audience { get; set; } = "FinTransfer.Web";
    public int ExpiryMinutes { get; set; } = 60;

    public byte[] KeyBytes => Encoding.UTF8.GetBytes(Key);
}
