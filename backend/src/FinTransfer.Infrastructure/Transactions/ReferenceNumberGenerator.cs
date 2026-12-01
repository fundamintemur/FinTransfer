using System.Security.Cryptography;

namespace FinTransfer.Infrastructure.Transactions;

public static class ReferenceNumberGenerator
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Next(DateTimeOffset now)
    {
        Span<char> body = stackalloc char[8];
        Span<byte> bytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(bytes);
        for (var index = 0; index < body.Length; index++)
        {
            body[index] = Alphabet[bytes[index] % Alphabet.Length];
        }

        return $"FT-{now:yyyyMMdd}-{new string(body)}";
    }
}
