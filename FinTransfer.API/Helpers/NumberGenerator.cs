using System.Security.Cryptography;

namespace FinTransfer.API.Helpers;

public static class NumberGenerator
{
    // Benzersizliği veritabanındaki unique index garanti eder.
    public static string AccountNumber() =>
        "1000" + string.Concat(Enumerable.Range(0, 12).Select(_ => RandomNumberGenerator.GetInt32(10)));

    public static string TransactionReference(DateTime utcNow) =>
        $"TXN-{utcNow:yyyyMMdd}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(8))}";
}
