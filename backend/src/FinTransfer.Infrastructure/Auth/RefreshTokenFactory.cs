using System.Security.Cryptography;
using System.Text;
using FinTransfer.Application.Abstractions;

namespace FinTransfer.Infrastructure.Auth;

public sealed class RefreshTokenFactory : IRefreshTokenFactory
{
    public string Generate()
    {
        return Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
    }

    public string Hash(string rawToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
