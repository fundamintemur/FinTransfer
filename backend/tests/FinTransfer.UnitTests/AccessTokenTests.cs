using System.IdentityModel.Tokens.Jwt;
using FinTransfer.Application.Auth;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.Auth;
using Microsoft.Extensions.Options;

namespace FinTransfer.UnitTests;

public class AccessTokenTests
{
    [Fact]
    public void Access_token_carries_id_and_role_but_not_email_or_password()
    {
        const string password = "Dev-Customer-12345";
        var customer = Customer.Open("Ayşe", "Yılmaz", "ayse@example.com", "stored-hash", CustomerRole.Customer, LedgerSamples.Now);
        var issuer = new JwtAccessTokenIssuer(Options.Create(new JwtOptions
        {
            Issuer = "FinTransfer.Tests",
            Audience = "FinTransfer.Tests",
            AccessTokenMinutes = 15,
            SigningKey = new string('k', 40),
        }));

        var token = issuer.Issue(customer.Id, customer.Role, LedgerSamples.Now, out var expiresAt);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Equal(customer.Id.ToString(), jwt.Subject);
        Assert.Equal("Customer", jwt.Claims.Single(claim => claim.Type == JwtAccessTokenIssuer.RoleClaim).Value);
        Assert.Equal(LedgerSamples.Now.AddMinutes(15).UtcDateTime, expiresAt.UtcDateTime);
        Assert.DoesNotContain(jwt.Claims, claim => claim.Value.Contains(customer.Email, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(password, token, StringComparison.Ordinal);
        Assert.DoesNotContain("stored-hash", token, StringComparison.Ordinal);
    }
}
