using FinTransfer.API.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.API.Controllers;

// Varsayılan olarak her uç JWT ister; yalnızca AuthController herkese açıktır.
[ApiController]
[Authorize]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected CurrentUser Me => CurrentUser.From(User);
}
