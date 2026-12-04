using FinTransfer.API.DTOs;
using FinTransfer.API.Models;
using FinTransfer.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.API.Controllers;

// Bilinçli olarak PUT/PATCH/DELETE yoktur: finansal kayıtlar değiştirilemez.
[Route("api/transactions")]
public class TransactionsController(TransactionService transactionService, TransactionQueryService queryService) : ApiControllerBase
{
    private const string KeyHeader = "Idempotency-Key";

    [HttpPost("deposit")]
    public async Task<IActionResult> Deposit(MoneyRequest depositRequest,
        [FromHeader(Name = KeyHeader)] string? idempotencyKey, CancellationToken ct) =>
        ToResponse(await transactionService.DepositAsync(depositRequest, idempotencyKey, Me, ct));

    [HttpPost("withdraw")]
    public async Task<IActionResult> Withdraw(MoneyRequest withdrawRequest,
        [FromHeader(Name = KeyHeader)] string? idempotencyKey, CancellationToken ct) =>
        ToResponse(await transactionService.WithdrawAsync(withdrawRequest, idempotencyKey, Me, ct));

    [HttpPost("transfer")]
    public async Task<IActionResult> Transfer(TransferRequest transferRequest,
        [FromHeader(Name = KeyHeader)] string? idempotencyKey, CancellationToken ct) =>
        ToResponse(await transactionService.TransferAsync(transferRequest, idempotencyKey, Me, ct));

    [HttpGet]
    public async Task<ActionResult<PagedResponse<TransactionResponse>>> List(
        [FromQuery] TransactionQuery query, CancellationToken ct) =>
        Ok(await queryService.ListAsync(query, Me, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TransactionResponse>> Get(Guid id, CancellationToken ct) =>
        Ok(await queryService.GetAsync(id, Me, ct));

    // 201: yeni işlem, 200: tekrar gönderilen istek, 422: kaydedilmiş başarısız işlem.
    private IActionResult ToResponse(OperationResult operation)
    {
        if (operation.Replayed) Response.Headers["Idempotent-Replayed"] = "true";
        var status = operation.Transaction.Status == TransactionStatus.Failed ? 422 : operation.Replayed ? 200 : 201;
        return StatusCode(status, operation.Transaction);
    }
}
