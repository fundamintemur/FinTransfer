namespace FinTransfer.API.Helpers;

// Para kuralları. C# tarafında decimal, veritabanında numeric(18,2) kullanılır; float/double yuvarlama hatası yapar.
public static class MoneyRules
{
    public const decimal MaxAmount = 1_000_000_000m;
    public static readonly string[] Currencies = ["TRY", "USD", "EUR", "GBP"];

    /// <summary>Tutar geçerliyse null, değilse hata mesajı döner.</summary>
    public static string? ValidateAmount(decimal amount)
    {
        if (amount <= 0) return "Tutar sıfırdan büyük olmalı.";
        if (amount > MaxAmount) return "Tutar, tek işlemde izin verilen üst sınırı aşıyor.";
        if (decimal.Round(amount, 2) != amount) return "Tutarda virgülden sonra en fazla 2 basamak olabilir.";
        return null;
    }
}
