using FinTransfer.Application.Auth;

namespace FinTransfer.UnitTests;

public class RegisterRequestValidatorTests
{
    private readonly RegisterRequestValidator _validator = new();

    [Fact]
    public void Rejects_a_short_password_and_a_broken_email()
    {
        var result = _validator.Validate(new RegisterRequest("Ayşe", "Yılmaz", "ayse.example.com", "short"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(RegisterRequest.Email));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(RegisterRequest.Password));
    }
}
