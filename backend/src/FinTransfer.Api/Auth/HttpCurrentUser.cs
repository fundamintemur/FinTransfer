using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinTransfer.Application.Abstractions;
using FinTransfer.Infrastructure.Auth;

namespace FinTransfer.Api.Auth;

public sealed class HttpCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public HttpCurrentUser(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    private ClaimsPrincipal? User => _accessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public Guid? CustomerId
    {
        get
        {
            var value = User?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public string? Role => User?.FindFirst(JwtAccessTokenIssuer.RoleClaim)?.Value
        ?? User?.FindFirst(ClaimTypes.Role)?.Value;
}
