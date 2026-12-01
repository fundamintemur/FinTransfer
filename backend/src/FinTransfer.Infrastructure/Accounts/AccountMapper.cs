using FinTransfer.Application.Accounts;
using FinTransfer.Domain;
using FinTransfer.Domain.Entities;

namespace FinTransfer.Infrastructure.Accounts;

public static class AccountMapper
{
    public static AccountResponse ToResponse(Account account)
    {
        return new AccountResponse(
            account.Id,
            account.CustomerId,
            account.AccountNumber,
            account.Name,
            Money.Format(account.Balance),
            Money.CurrencyCode,
            account.Status.ToString(),
            account.Type.ToString(),
            account.CreatedAt);
    }
}
