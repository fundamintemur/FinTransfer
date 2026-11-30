using FinTransfer.Domain.Exceptions;

namespace FinTransfer.Domain;

public static class MoneyRules
{
    public static void EnsurePositive(decimal amount)
    {
        if (amount <= 0)
        {
            throw new InvalidAmountException();
        }

        EnsureFitsColumn(amount);
    }

    public static void EnsureFitsColumn(decimal amount)
    {
        if (amount > Money.MaxAmount || amount < -Money.MaxAmount)
        {
            throw new DomainException(
                "amount_overflow",
                "Tutar numeric(18,2) sınırının dışındadır.");
        }

        if (decimal.Round(amount, Money.Scale) != amount)
        {
            throw new AmountScaleException();
        }
    }
}
