using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Auth;
using FinTransfer.Application.History;
using FinTransfer.Application.Transactions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/transactions")]
[ApiExplorerSettings(GroupName = "Transactions")]
public sealed class TransactionsController : ControllerBase
{
    public const string IdempotencyHeader = "Idempotency-Key";

    private readonly ITransactionService _transactions;
    private readonly IHistoryService _history;

    public TransactionsController(ITransactionService transactions, IHistoryService history)
    {
        _transactions = transactions;
        _history = history;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<TransactionListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<TransactionListItemResponse>>> List(
        [FromQuery] HistoryQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _history.ListVisibleAsync(query, cancellationToken));
    }

    [HttpPost("deposit")]
    [ProducesResponseType(typeof(TransactionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<ActionResult<TransactionResponse>> Deposit(DepositRequest request, CancellationToken cancellationToken)
    {
        return Execute(service => service.DepositAsync(request, ReadIdempotencyKey(), cancellationToken));
    }

    [HttpPost("withdraw")]
    [ProducesResponseType(typeof(TransactionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<ActionResult<TransactionResponse>> Withdraw(WithdrawRequest request, CancellationToken cancellationToken)
    {
        return Execute(service => service.WithdrawAsync(request, ReadIdempotencyKey(), cancellationToken));
    }

    [HttpPost("transfer")]
    [ProducesResponseType(typeof(TransactionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<ActionResult<TransactionResponse>> Transfer(TransferRequest request, CancellationToken cancellationToken)
    {
        return Execute(service => service.TransferAsync(request, ReadIdempotencyKey(), cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(TransactionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransactionResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _transactions.GetAsync(id, cancellationToken));
    }

    private async Task<ActionResult<TransactionResponse>> Execute(
        Func<ITransactionService, Task<TransactionResponse>> action)
    {
        return Ok(await action(_transactions));
    }

    private string ReadIdempotencyKey()
    {
        if (!Request.Headers.TryGetValue(IdempotencyHeader, out var value) || string.IsNullOrWhiteSpace(value))
        {
            throw new AppException("idempotency_key_required", "Idempotency-Key başlığı zorunludur.");
        }

        return value.ToString();
    }
}
