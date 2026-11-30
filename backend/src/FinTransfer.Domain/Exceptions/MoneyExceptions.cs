namespace FinTransfer.Domain.Exceptions;

public sealed class InvalidAmountException : DomainException
{
    public InvalidAmountException()
        : base("amount_not_positive", "Tutar sıfırdan büyük olmalıdır.")
    {
    }
}

public sealed class AmountScaleException : DomainException
{
    public AmountScaleException()
        : base("amount_scale", "Tutar en fazla iki kuruş basamağı taşıyabilir.")
    {
    }
}

public sealed class InsufficientBalanceException : DomainException
{
    public InsufficientBalanceException()
        : base("insufficient_balance", "Hesabın kullanılabilir bakiyesi bu işlem için yetmiyor.")
    {
    }
}

public sealed class AccountNotActiveException : DomainException
{
    public AccountNotActiveException()
        : base("account_not_active", "Hesap pasif olduğu için para hareketi yapılamaz.")
    {
    }
}
