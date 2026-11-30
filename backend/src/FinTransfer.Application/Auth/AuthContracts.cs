namespace FinTransfer.Application.Auth;

public sealed record RegisterRequest(string FirstName, string LastName, string Email, string Password);

public sealed record LoginRequest(string Email, string Password);

public sealed record CurrentUserResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string Role);

public sealed record AccessTokenResponse(
    string AccessToken,
    DateTimeOffset AccessExpiresAt,
    CurrentUserResponse User);

public sealed record AuthSession(
    string AccessToken,
    DateTimeOffset AccessExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshExpiresAt,
    CurrentUserResponse User)
{
    public AccessTokenResponse ToResponse() => new(AccessToken, AccessExpiresAt, User);
}
