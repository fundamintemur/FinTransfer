namespace FinTransfer.Infrastructure.Auth;

/// <summary>
/// Yalnızca Development ortamında açılan örnek kullanıcılar. Üretimde otomatik eklenmez.
/// </summary>
public static class DevSeed
{
    public const string CustomerEmail = "dev.customer@fintransfer.local";

    public const string CustomerPassword = "Dev-Customer-12345";

    public const string BackOfficeEmail = "dev.backoffice@fintransfer.local";

    public const string BackOfficePassword = "Dev-BackOffice-12345";

    public const string CashAccountNumber = "FT-CASH000001";
}
