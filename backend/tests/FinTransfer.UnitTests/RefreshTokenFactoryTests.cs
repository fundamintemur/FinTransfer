using FinTransfer.Infrastructure.Auth;

namespace FinTransfer.UnitTests;

public class RefreshTokenFactoryTests
{
    private readonly RefreshTokenFactory _factory = new();

    [Fact]
    public void Generate_returns_a_256_bit_token_that_is_not_the_stored_hash()
    {
        var raw = _factory.Generate();
        var hash = _factory.Hash(raw);

        Assert.Equal(43, raw.Length);
        Assert.Equal(64, hash.Length);
        Assert.NotEqual(raw, hash);
        Assert.Equal(hash, _factory.Hash(raw));
        Assert.DoesNotContain('+', raw);
        Assert.DoesNotContain('/', raw);
        Assert.Equal(32, Decode(raw).Length);
    }

    private static byte[] Decode(string raw)
    {
        var padded = raw.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=');
        return Convert.FromBase64String(padded);
    }
}
