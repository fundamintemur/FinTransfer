using FinTransfer.Application.Auth;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;

namespace FinTransfer.Application.Access;

public static class ResourceAccess
{
    public static void EnsureCustomerVisible(bool isBackOffice, Guid currentCustomerId, Customer customer)
    {
        ArgumentNullException.ThrowIfNull(customer);

        if (customer.Role == CustomerRole.System)
        {
            throw new AppException("customer_not_found", "Müşteri bulunamadı.");
        }

        if (!isBackOffice && customer.Id != currentCustomerId)
        {
            throw new AppException("forbidden", "Bu müşteriyi görmeye yetkiniz yok.");
        }
    }

    public static void EnsureAccountVisible(bool isBackOffice, Guid currentCustomerId, Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (account.Type == AccountType.SystemCash && !isBackOffice)
        {
            throw new AppException("account_not_found", "Hesap bulunamadı.");
        }

        if (!isBackOffice && account.CustomerId != currentCustomerId)
        {
            throw new AppException("forbidden", "Bu hesabı görmeye yetkiniz yok.");
        }
    }
}
