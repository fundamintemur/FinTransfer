using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace FinTransfer.API.Helpers;

/// <summary>Aynı Idempotency-Key'in farklı bir istekle kullanılmasını yakalamak için.</summary>
public static class RequestHasher
{
    public static string Hash(string type, Guid? accountId, string? destinationNumber, decimal amount, string? description)
    {
        // 10, 10.0 ve 10.00 aynı istek sayılır.
        var canonical = JsonSerializer.Serialize(new object?[]
        {
            type, accountId, destinationNumber, amount.ToString("F2", CultureInfo.InvariantCulture), description
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
