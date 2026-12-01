using System.Security.Cryptography;

namespace FinTransfer.Infrastructure.Accounts;

public static class AccountNumberGenerator
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Next()
    {
        Span<char> body = stackalloc char[10];
        Span<byte> bytes = stackalloc byte[10];
        RandomNumberGenerator.Fill(bytes);
        for (var index = 0; index < body.Length; index++)
        {
            body[index] = Alphabet[bytes[index] % Alphabet.Length];
        }

        return $"FT-{new string(body)}";
    }
}
