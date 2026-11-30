using FinTransfer.Api.Auth;
using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.Api.Controllers;

[ApiController]
[Route("api/auth")]
[ApiExplorerSettings(GroupName = "Auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly ICurrentUser _currentUser;

    public AuthController(IAuthService auth, ICurrentUser currentUser)
    {
        _auth = auth;
        _currentUser = currentUser;
    }

    [HttpPost("register")]
    [ProducesResponseType(typeof(AccessTokenResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var session = await _auth.RegisterAsync(request, cancellationToken);
        SetRefreshCookie(session);
        return StatusCode(StatusCodes.Status201Created, session.ToResponse());
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(AccessTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AccessTokenResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var session = await _auth.LoginAsync(request, cancellationToken);
        SetRefreshCookie(session);
        return Ok(session.ToResponse());
    }

    [HttpPost("refresh")]
    [RequiresFinTransferHeader]
    [ProducesResponseType(typeof(AccessTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AccessTokenResponse>> Refresh(CancellationToken cancellationToken)
    {
        var session = await _auth.RefreshAsync(ReadRefreshCookie(), cancellationToken);
        SetRefreshCookie(session);
        return Ok(session.ToResponse());
    }

    [HttpPost("logout")]
    [RequiresFinTransferHeader]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _auth.LogoutAsync(ReadRefreshCookie(), cancellationToken);
        Response.Cookies.Delete(AuthCookies.RefreshCookieName, AuthCookies.Clear(Request.IsHttps));
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(CurrentUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CurrentUserResponse>> Me(CancellationToken cancellationToken)
    {
        if (_currentUser.CustomerId is not Guid customerId)
        {
            throw new AppException("unauthorized", "Oturum bulunamadı.");
        }

        return Ok(await _auth.GetMeAsync(customerId, cancellationToken));
    }

    private void SetRefreshCookie(AuthSession session)
    {
        Response.Cookies.Append(
            AuthCookies.RefreshCookieName,
            session.RefreshToken,
            AuthCookies.Create(session.RefreshExpiresAt, Request.IsHttps));
    }

    private string ReadRefreshCookie()
    {
        return Request.Cookies.TryGetValue(AuthCookies.RefreshCookieName, out var value) ? value ?? string.Empty : string.Empty;
    }
}
