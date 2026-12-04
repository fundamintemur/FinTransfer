using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinTransfer.API.Data;
using FinTransfer.API.DTOs;
using FinTransfer.API.Helpers;
using FinTransfer.API.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FinTransfer.API.Services;

/// <summary>Kayıt, giriş ve JWT üretimi. Şifreler düz metin saklanmaz; PasswordHasher (PBKDF2) kullanılır.</summary>
public class AuthService(AppDbContext db, IPasswordHasher<User> hasher, IOptions<JwtOptions> options)
{
    // Kullanıcı yokken de hash doğrulaması yapılır; yanıt süresinden e-posta tahmini zorlaşır.
    private static readonly Lazy<string> DummyHash =
        new(() => new PasswordHasher<User>().HashPassword(new User(), Guid.NewGuid().ToString()));

    /// <summary>Yeni müşteri + Customer rolünde kullanıcı oluşturur ve token döner.</summary>
    public async Task<AuthResponse> RegisterAsync(RegisterRequest r, CancellationToken ct)
    {
        var email = r.Email.Trim().ToLowerInvariant();
        // Önceden açılmış bir müşteri kaydı e-posta doğrulaması olmadan sahiplenilemez.
        if (await db.Users.AnyAsync(u => u.Email == email, ct) || await db.Customers.AnyAsync(c => c.Email == email, ct))
            throw ApiException.Conflict("Bu e-posta ile kayıt oluşturulamıyor.");

        var customer = new Customer
        {
            FirstName = r.FirstName.Trim(), LastName = r.LastName.Trim(), Email = email, Phone = r.Phone?.Trim()
        };
        var user = new User { Email = email, Role = UserRole.Customer, CustomerId = customer.Id, Customer = customer };
        user.PasswordHash = hasher.HashPassword(user, r.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return CreateToken(user);
    }

    // JWT giriş: e-posta ve şifre doğruysa imzalı bir token üretilir. Sonraki istekler bu token ile tanınır.
    public async Task<AuthResponse> LoginAsync(LoginRequest r, CancellationToken ct)
    {
        var email = r.Email.Trim().ToLowerInvariant();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email, ct);
        var result = hasher.VerifyHashedPassword(user ?? new User(), user?.PasswordHash ?? DummyHash.Value, r.Password);
        if (user is null || result == PasswordVerificationResult.Failed)
            throw new ApiException(401, "E-posta veya şifre hatalı.");
        return CreateToken(user);
    }

    // Token içinde kullanıcı id, e-posta, rol (Admin/Customer) ve varsa customerId vardır. Sunucu Jwt:Key ile imzalar.
    private AuthResponse CreateToken(User user)
    {
        var jwt = options.Value;
        var expires = DateTime.UtcNow.AddMinutes(jwt.ExpiryMinutes);
        var claims = new List<Claim>
        {
            new("sub", user.Id.ToString()),
            new("email", user.Email),
            new("role", user.Role.ToString()),
            new("jti", Guid.NewGuid().ToString())
        };
        if (user.CustomerId is { } customerId) claims.Add(new Claim("customerId", customerId.ToString()));

        var token = new JwtSecurityToken(jwt.Issuer, jwt.Audience, claims, expires: expires,
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(jwt.KeyBytes), SecurityAlgorithms.HmacSha256));
        return new AuthResponse(new JwtSecurityTokenHandler().WriteToken(token), expires, user.Email,
            user.Role.ToString(), user.CustomerId);
    }
}
