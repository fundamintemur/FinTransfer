using FinTransfer.API.DTOs;
using FinTransfer.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FinTransfer.API.Controllers;

// Kayıt ve giriş herkese açıktır; şifre denemelerini yavaşlatmak için IP başına hız limiti vardır.
[Route("api/auth")]
[AllowAnonymous]
[EnableRateLimiting("auth")]
public class AuthController(AuthService auth) : ApiControllerBase
{
    /// <summary>Yeni müşteri ve giriş hesabı oluşturur; başarılı olursa hemen JWT döner.</summary>
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct) =>
        StatusCode(201, await auth.RegisterAsync(request, ct));

    /// <summary>E-posta ve şifreyi kontrol eder, JWT üretir. Sonraki istekler Authorization: Bearer ile gider.</summary>
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct) =>
        Ok(await auth.LoginAsync(request, ct));
}
