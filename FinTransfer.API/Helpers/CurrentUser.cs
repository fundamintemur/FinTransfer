using System.Security.Claims;
using FinTransfer.API.Models;

namespace FinTransfer.API.Helpers;

/// <summary>JWT claim'lerinden türetilen kullanıcı. Admin her müşteriye erişir, Customer yalnızca kendisine.</summary>
public record CurrentUser(Guid UserId, UserRole Role, Guid? CustomerId)
{
    public bool IsAdmin => Role == UserRole.Admin;

    // Yetki ayrımı burada: başkasının hesabı istenirse controller 404 döner (varlık sızdırılmaz).
    public bool CanAccessCustomer(Guid customerId) => IsAdmin || CustomerId == customerId;

    public static CurrentUser From(ClaimsPrincipal principal)
    {
        if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId) ||
            !Enum.TryParse<UserRole>(principal.FindFirstValue("role"), out var role))
            throw new ApiException(401, "Oturum geçersiz, lütfen yeniden giriş yapın.");
        Guid? customerId = Guid.TryParse(principal.FindFirstValue("customerId"), out var parsedCustomerId) ? parsedCustomerId : null;
        return new CurrentUser(userId, role, customerId);
    }
}
