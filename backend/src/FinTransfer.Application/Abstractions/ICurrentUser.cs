namespace FinTransfer.Application.Abstractions;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid? CustomerId { get; }

    string? Role { get; }
}
