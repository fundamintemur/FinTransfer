using FinTransfer.Domain.Exceptions;

namespace FinTransfer.UnitTests;

public class RefreshTokenTests
{
    [Fact]
    public void Issue_stores_only_the_normalized_hash_and_revocation_keeps_the_row()
    {
        var createdAt = LedgerSamples.Now;
        var token = Domain.Entities.RefreshToken.Issue(
            Guid.NewGuid(),
            LedgerSamples.RequestHash.ToUpperInvariant(),
            createdAt,
            createdAt.AddDays(7));

        Assert.Equal(LedgerSamples.RequestHash, token.TokenHash);
        Assert.True(token.IsActive(createdAt));
        Assert.False(token.IsActive(createdAt.AddDays(7)));

        var replacement = new string('c', 64);
        token.Revoke(createdAt.AddMinutes(1), replacement);

        Assert.NotNull(token.RevokedAt);
        Assert.Equal(replacement, token.ReplacedByTokenHash);
        Assert.False(token.IsActive(createdAt.AddMinutes(1)));
        Assert.Equal(LedgerSamples.RequestHash, token.TokenHash);
    }

    [Fact]
    public void Plaintext_or_short_hash_is_rejected()
    {
        var exception = Assert.Throws<DomainException>(() =>
            Domain.Entities.RefreshToken.Issue(
                Guid.NewGuid(),
                "not-a-hash",
                LedgerSamples.Now,
                LedgerSamples.Now.AddDays(1)));

        Assert.Equal("token_hash", exception.Code);
    }
}
