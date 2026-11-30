namespace FinTransfer.Domain.Enums;

/// <summary>
/// Müşteri hesabı yükümlülüktür: alacak bakiyeyi artırır.
/// Kasa varlıktır: borç bakiyeyi artırır.
/// </summary>
public enum AccountType
{
    CustomerLiability = 1,
    SystemCash = 2,
}
