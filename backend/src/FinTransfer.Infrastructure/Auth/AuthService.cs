using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Auth;
using FinTransfer.Domain.Entities;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace FinTransfer.Infrastructure.Auth;

public sealed class AuthService : IAuthService
{
    private static readonly string DummyPasswordHash = new Pbkdf2PasswordHasher().Hash("dummy-not-a-customer");

    private readonly AppDbContext _database;
    private readonly IPasswordHasher _passwords;
    private readonly IAccessTokenIssuer _accessTokens;
    private readonly IRefreshTokenFactory _refreshTokens;
    private readonly TimeProvider _time;
    private readonly JwtOptions _jwt;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        AppDbContext database,
        IPasswordHasher passwords,
        IAccessTokenIssuer accessTokens,
        IRefreshTokenFactory refreshTokens,
        TimeProvider time,
        IOptions<JwtOptions> jwt,
        ILogger<AuthService> logger)
    {
        _database = database;
        _passwords = passwords;
        _accessTokens = accessTokens;
        _refreshTokens = refreshTokens;
        _time = time;
        _jwt = jwt.Value;
        _logger = logger;
    }

    public async Task<AuthSession> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var email = Customer.NormalizeEmail(request.Email);
        if (email == Customer.SystemEmail)
        {
            throw new AppException("email_reserved", "Bu e-posta kullanılamaz.");
        }

        if (await _database.Customers.AnyAsync(customer => customer.Email == email, cancellationToken))
        {
            throw new AppException("email_taken", "Bu e-posta ile kayıt zaten var.");
        }

        var now = _time.GetUtcNow();
        var customer = Customer.Open(
            request.FirstName,
            request.LastName,
            email,
            _passwords.Hash(request.Password),
            CustomerRole.Customer,
            now);

        _database.Customers.Add(customer);
        try
        {
            await _database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new AppException("email_taken", "Bu e-posta ile kayıt zaten var.");
        }

        _logger.LogInformation("Müşteri kaydı açıldı. CustomerId: {CustomerId}", customer.Id);
        return await IssueSessionAsync(customer, now, cancellationToken);
    }

    public async Task<AuthSession> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = Customer.NormalizeEmail(request.Email);
        var customer = await _database.Customers.SingleOrDefaultAsync(item => item.Email == email, cancellationToken);

        if (customer?.Role == CustomerRole.System)
        {
            _logger.LogInformation("Sistem kasası giriş denemesi reddedildi.");
            throw new AppException("system_login_forbidden", "Bu hesapla giriş yapılamaz.");
        }

        var hash = customer?.PasswordHash ?? DummyPasswordHash;
        var passwordMatches = _passwords.Verify(hash, request.Password);
        if (customer is null || !passwordMatches)
        {
            throw new AppException("invalid_credentials", "E-posta veya parola hatalı.");
        }

        if (!customer.CanSignIn)
        {
            throw new AppException("account_inactive", "Hesap pasif olduğu için giriş yapılamaz.");
        }

        _logger.LogInformation("Giriş başarılı. CustomerId: {CustomerId}", customer.Id);
        return await IssueSessionAsync(customer, _time.GetUtcNow(), cancellationToken);
    }

    public async Task<AuthSession> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new AppException("refresh_invalid", "Yenileme belirteci geçersiz.");
        }

        var now = _time.GetUtcNow();
        var hash = _refreshTokens.Hash(refreshToken);
        var existing = await _database.RefreshTokens.SingleOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);
        if (existing is null)
        {
            throw new AppException("refresh_invalid", "Yenileme belirteci geçersiz.");
        }

        if (existing.RevokedAt is not null)
        {
            await RevokeActiveFamilyAsync(existing.CustomerId, now, cancellationToken);
            _logger.LogWarning("İptal edilmiş yenileme belirteci yeniden geldi. CustomerId: {CustomerId}", existing.CustomerId);
            throw new AppException("refresh_reused", "Yenileme belirteci yeniden kullanıldı. Oturum kapatıldı.");
        }

        if (!existing.IsActive(now))
        {
            throw new AppException("refresh_invalid", "Yenileme belirteci geçersiz.");
        }

        var customer = await _database.Customers.SingleOrDefaultAsync(item => item.Id == existing.CustomerId, cancellationToken);
        if (customer is null || !customer.CanSignIn)
        {
            existing.Revoke(now, null);
            await _database.SaveChangesAsync(cancellationToken);
            throw new AppException("refresh_invalid", "Yenileme belirteci geçersiz.");
        }

        var rawToken = _refreshTokens.Generate();
        var nextHash = _refreshTokens.Hash(rawToken);
        existing.Revoke(now, nextHash);
        var created = RefreshToken.Issue(customer.Id, nextHash, now, now.AddDays(_jwt.RefreshTokenDays));
        _database.RefreshTokens.Add(created);
        await _database.SaveChangesAsync(cancellationToken);

        var accessToken = _accessTokens.Issue(customer.Id, customer.Role, now, out var accessExpiresAt);
        return new AuthSession(accessToken, accessExpiresAt, rawToken, created.ExpiresAt, ToProfile(customer));
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var hash = _refreshTokens.Hash(refreshToken);
        var existing = await _database.RefreshTokens.SingleOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);
        if (existing is null || existing.RevokedAt is not null)
        {
            return;
        }

        existing.Revoke(_time.GetUtcNow(), null);
        await _database.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Oturum kapatıldı. CustomerId: {CustomerId}", existing.CustomerId);
    }

    public async Task<CurrentUserResponse> GetMeAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var customer = await _database.Customers.SingleOrDefaultAsync(item => item.Id == customerId, cancellationToken);
        if (customer is null)
        {
            throw new AppException("unauthorized", "Oturum bulunamadı.");
        }

        if (!customer.CanSignIn)
        {
            throw new AppException("account_inactive", "Hesap pasif olduğu için oturum kullanılamaz.");
        }

        return ToProfile(customer);
    }

    private async Task<AuthSession> IssueSessionAsync(Customer customer, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rawToken = _refreshTokens.Generate();
        var refresh = RefreshToken.Issue(
            customer.Id,
            _refreshTokens.Hash(rawToken),
            now,
            now.AddDays(_jwt.RefreshTokenDays));
        _database.RefreshTokens.Add(refresh);
        await _database.SaveChangesAsync(cancellationToken);

        var accessToken = _accessTokens.Issue(customer.Id, customer.Role, now, out var accessExpiresAt);
        return new AuthSession(accessToken, accessExpiresAt, rawToken, refresh.ExpiresAt, ToProfile(customer));
    }

    private async Task RevokeActiveFamilyAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var active = await _database.RefreshTokens
            .Where(token => token.CustomerId == customerId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in active)
        {
            token.Revoke(now, null);
        }

        if (active.Count > 0)
        {
            await _database.SaveChangesAsync(cancellationToken);
        }
    }

    private static CurrentUserResponse ToProfile(Customer customer)
    {
        return new CurrentUserResponse(
            customer.Id,
            customer.FirstName,
            customer.LastName,
            customer.Email,
            customer.Role.ToString());
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgres && postgres.SqlState == PostgresErrorCodes.UniqueViolation;
    }
}
