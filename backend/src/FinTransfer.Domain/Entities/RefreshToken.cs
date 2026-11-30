using FinTransfer.Domain.Exceptions;

namespace FinTransfer.Domain.Entities;

public sealed class RefreshToken
{
    private RefreshToken()
    {
    }

    public Guid Id { get; private set; }

    public Guid CustomerId { get; private set; }

    public string TokenHash { get; private set; } = null!;

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? ReplacedByTokenHash { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    public static RefreshToken Issue(Guid customerId, string tokenHash, DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        if (customerId == Guid.Empty)
        {
            throw new DomainException("customer_required", "Yenileme belirtecinin müşterisi olmalıdır.");
        }

        if (expiresAt <= createdAt)
        {
            throw new DomainException("refresh_expiry_invalid", "Yenileme belirtecinin süresi oluşturulmadan önce bitemez.");
        }

        return new RefreshToken
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            TokenHash = Transaction.NormalizeHash(tokenHash, "token_hash"),
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
        };
    }

    public void Revoke(DateTimeOffset now, string? replacedByTokenHash)
    {
        if (RevokedAt is not null)
        {
            throw new DomainException("refresh_already_revoked", "Yenileme belirteci zaten iptal edilmiş.");
        }

        RevokedAt = now;
        ReplacedByTokenHash = replacedByTokenHash is null
            ? null
            : Transaction.NormalizeHash(replacedByTokenHash, "token_hash");
    }
}
