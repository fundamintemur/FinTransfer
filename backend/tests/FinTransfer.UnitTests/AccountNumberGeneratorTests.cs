using FinTransfer.Domain;
using FinTransfer.Domain.Entities;
using FinTransfer.Infrastructure.Accounts;

namespace FinTransfer.UnitTests;

public class AccountNumberGeneratorTests
{
    [Fact]
    public void Next_produces_distinct_ft_numbers_the_domain_accepts()
    {
        var numbers = Enumerable.Range(0, 20).Select(_ => AccountNumberGenerator.Next()).ToArray();

        Assert.Equal(numbers.Length, numbers.Distinct(StringComparer.Ordinal).Count());
        Assert.All(numbers, number =>
        {
            Assert.StartsWith("FT-", number, StringComparison.Ordinal);
            Assert.Equal(number, Account.NormalizeAccountNumber(number));
        });
    }

    [Fact]
    public void Balance_is_formatted_with_two_decimal_places()
    {
        Assert.Equal("0.00", Money.Format(0m));
        Assert.Equal("10.50", Money.Format(10.5m));
    }
}
