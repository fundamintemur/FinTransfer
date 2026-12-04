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
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest registerRequest, CancellationToken ct) =>
        StatusCode(201, await auth.RegisterAsync(registerRequest, ct));

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest loginRequest, CancellationToken ct) =>
        Ok(await auth.LoginAsync(loginRequest, ct));
}
