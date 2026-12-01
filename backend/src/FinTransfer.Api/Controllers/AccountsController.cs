using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Accounts;
using FinTransfer.Application.History;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/accounts")]
[ApiExplorerSettings(GroupName = "Accounts")]
public sealed class AccountsController : ControllerBase
{
    private readonly IAccountService _accounts;
    private readonly IHistoryService _history;

    public AccountsController(IAccountService accounts, IHistoryService history)
    {
        _accounts = accounts;
        _history = history;
    }

    [HttpPost]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AccountResponse>> Create(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var account = await _accounts.CreateAsync(request, cancellationToken);
        return Created($"/api/accounts/{account.Id}", account);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AccountResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<AccountResponse>>> List(CancellationToken cancellationToken)
    {
        return Ok(await _accounts.ListAsync(cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AccountResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _accounts.GetAsync(id, cancellationToken));
    }

    [HttpGet("{id:guid}/balance")]
    [ProducesResponseType(typeof(BalanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BalanceResponse>> Balance(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _accounts.GetBalanceAsync(id, cancellationToken));
    }

    [HttpGet("{id:guid}/transactions")]
    [ProducesResponseType(typeof(PagedResult<TransactionListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<TransactionListItemResponse>>> Transactions(
        Guid id,
        [FromQuery] HistoryQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _history.ListForAccountAsync(id, query, cancellationToken));
    }

    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> ChangeStatus(
        Guid id,
        ChangeAccountStatusRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _accounts.ChangeStatusAsync(id, request, cancellationToken));
    }
}
