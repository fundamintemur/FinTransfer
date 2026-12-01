using FinTransfer.Domain;

namespace FinTransfer.UnitTests;

public class MoneyTests
{
    [Fact]
    public void Scale_is_two_decimal_places_of_lira()
    {
        Assert.Equal("FinTransfer.Domain", typeof(Money).Assembly.GetName().Name);
        Assert.Equal(18, Money.Precision);
        Assert.Equal(2, Money.Scale);
        Assert.Equal("TRY", Money.CurrencyCode);
    }

    [Fact]
    public void Decimal_addition_of_tenths_is_exact()
    {
        const decimal sum = 0.10m + 0.20m;

        Assert.Equal(0.30m, sum);
    }
}
