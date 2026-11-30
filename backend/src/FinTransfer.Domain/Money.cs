using System.Globalization;

namespace FinTransfer.Domain;

/// <summary>
/// Parasal değerlerin tek ölçeği. Kodda <see cref="decimal"/>, PostgreSQL'de numeric(18,2).
/// </summary>
public static class Money
{
    public const int Precision = 18;

    public const int Scale = 2;

    public const string CurrencyCode = "TRY";

    /// <summary>
    /// numeric(18,2) üst sınırı: 16 basamak lira, 2 basamak kuruş.
    /// </summary>
    public const decimal MaxAmount = 9999999999999999.99m;

    public static string Format(decimal amount)
    {
        return amount.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
