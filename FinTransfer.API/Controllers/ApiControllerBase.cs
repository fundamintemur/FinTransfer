using FinTransfer.API.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.API.Controllers;

// Tüm API uçları varsayılan olarak JWT ister ([Authorize]). AuthController bunu [AllowAnonymous] ile açar.
[ApiController]
[Authorize]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    // JWT içindeki sub/role/customerId claim'lerinden o anki kullanıcıyı okur.
    protected CurrentUser Me => CurrentUser.From(User);
}
