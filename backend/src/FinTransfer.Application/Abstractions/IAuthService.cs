using FinTransfer.Application.Auth;

namespace FinTransfer.Application.Abstractions;

public interface IAuthService
{
    Task<AuthSession> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<AuthSession> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task<AuthSession> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken);

    Task<CurrentUserResponse> GetMeAsync(Guid customerId, CancellationToken cancellationToken);
}
