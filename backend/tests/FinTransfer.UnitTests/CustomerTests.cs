using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Domain.Exceptions;

namespace FinTransfer.UnitTests;

public class CustomerTests
{
    [Fact]
    public void Open_normalizes_email_and_allows_sign_in()
    {
        var customer = Customer.Open(
            "  Ayşe ",
            "Yılmaz",
            "Ada@Example.COM",
            "pbkdf2-placeholder",
            CustomerRole.Customer,
            LedgerSamples.Now);

        Assert.Equal("Ayşe", customer.FirstName);
        Assert.Equal("ada@example.com", customer.Email);
        Assert.True(customer.CanSignIn);
        Assert.Equal("Ayşe Y.", customer.MaskedName());
        Assert.NotEqual(Guid.Empty, customer.Id);
    }

    [Fact]
    public void System_customer_cannot_sign_in_or_be_deactivated()
    {
        var system = Customer.OpenSystem(LedgerSamples.Now);

        Assert.Equal(CustomerRole.System, system.Role);
        Assert.Equal(Customer.SystemEmail, system.Email);
        Assert.False(system.CanSignIn);

        var exception = Assert.Throws<DomainException>(system.Deactivate);
        Assert.Equal("system_customer_protected", exception.Code);
        Assert.True(system.IsActive);
    }

    [Fact]
    public void Deactivated_customer_cannot_sign_in()
    {
        var customer = LedgerSamples.Person("Berk", "Demir", "berk@example.com");

        customer.Deactivate();

        Assert.False(customer.IsActive);
        Assert.False(customer.CanSignIn);
    }

    [Fact]
    public void Open_rejects_invalid_email_and_system_role()
    {
        var email = Assert.Throws<DomainException>(() =>
            LedgerSamples.Person("Ada", "Test", "ada-example.com"));
        Assert.Equal("email_invalid", email.Code);

        var role = Assert.Throws<DomainException>(() =>
            Customer.Open("Ada", "Test", "ada@example.com", "hash", CustomerRole.System, LedgerSamples.Now));
        Assert.Equal("role_invalid", role.Code);
    }
}
