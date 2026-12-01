using FinTransfer.Infrastructure.Auth;

namespace FinTransfer.UnitTests;

public class PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void Hash_is_not_the_plain_password_and_verifies()
    {
        const string password = "Dev-Customer-12345";

        var hash = _hasher.Hash(password);

        Assert.NotEqual(password, hash);
        Assert.StartsWith("AQAAAA", hash, StringComparison.Ordinal);
        Assert.True(_hasher.Verify(hash, password));
        Assert.False(_hasher.Verify(hash, "Dev-Customer-12346"));
    }

    [Fact]
    public void Verify_rejects_empty_input()
    {
        var hash = _hasher.Hash("Dev-Customer-12345");

        Assert.False(_hasher.Verify(hash, string.Empty));
        Assert.False(_hasher.Verify(string.Empty, "Dev-Customer-12345"));
    }
}
