using FinTransfer.Application.Access;
using FinTransfer.Application.Auth;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;

namespace FinTransfer.UnitTests;

public class ResourceAccessTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Customer_cannot_see_another_customers_account()
    {
        var owner = Customer.Open("Ayşe", "Yılmaz", "ayse@example.com", "hash", CustomerRole.Customer, Now);
        var stranger = Customer.Open("Berk", "Demir", "berk@example.com", "hash", CustomerRole.Customer, Now);
        var account = Account.Open(owner.Id, "FT-1000000001", "Vadesiz", AccountType.CustomerLiability, Now);

        var exception = Assert.Throws<AppException>(() =>
            ResourceAccess.EnsureAccountVisible(isBackOffice: false, stranger.Id, account));

        Assert.Equal("forbidden", exception.Code);
    }

    [Fact]
    public void Customer_cannot_see_the_system_cash_account()
    {
        var system = Customer.OpenSystem(Now);
        var customer = Customer.Open("Ayşe", "Yılmaz", "ayse@example.com", "hash", CustomerRole.Customer, Now);
        var cash = Account.Open(system.Id, "FT-CASH000001", "Kasa", AccountType.SystemCash, Now);

        var exception = Assert.Throws<AppException>(() =>
            ResourceAccess.EnsureAccountVisible(isBackOffice: false, customer.Id, cash));

        Assert.Equal("account_not_found", exception.Code);
    }

    [Fact]
    public void BackOffice_can_inspect_a_customer_account_but_system_customer_stays_hidden()
    {
        var owner = Customer.Open("Ayşe", "Yılmaz", "ayse@example.com", "hash", CustomerRole.Customer, Now);
        var account = Account.Open(owner.Id, "FT-1000000001", "Vadesiz", AccountType.CustomerLiability, Now);
        var system = Customer.OpenSystem(Now);

        ResourceAccess.EnsureAccountVisible(isBackOffice: true, Guid.NewGuid(), account);

        var hidden = Assert.Throws<AppException>(() =>
            ResourceAccess.EnsureCustomerVisible(isBackOffice: true, Guid.NewGuid(), system));
        Assert.Equal("customer_not_found", hidden.Code);
    }
}
