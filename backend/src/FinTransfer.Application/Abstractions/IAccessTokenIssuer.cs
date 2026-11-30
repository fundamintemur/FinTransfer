using FinTransfer.Domain.Enums;

namespace FinTransfer.Application.Abstractions;

public interface IAccessTokenIssuer
{
    string Issue(Guid customerId, CustomerRole role, DateTimeOffset now, out DateTimeOffset expiresAt);
}
