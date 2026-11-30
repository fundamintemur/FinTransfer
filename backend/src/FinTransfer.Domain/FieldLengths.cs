namespace FinTransfer.Domain;

public static class FieldLengths
{
    public const int PersonName = 100;
    public const int Email = 256;
    public const int PasswordHash = 500;
    public const int AccountNumber = 32;
    public const int AccountName = 80;
    public const int ReferenceNumber = 40;
    public const int IdempotencyKey = 64;
    public const int Sha256Hex = 64;
    public const int FailureCode = 64;
    public const int FailureMessage = 400;
    public const int EnumValue = 32;
}
