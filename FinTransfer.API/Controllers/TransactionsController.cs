using FinTransfer.API.DTOs;
using FinTransfer.API.Models;
using FinTransfer.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.API.Controllers;

// Bilinçli olarak PUT/PATCH/DELETE yoktur: finansal kayıtlar değiştirilemez.
[Route("api/transactions")]
public class TransactionsController(TransactionService operations, TransactionQueryService queries) : ApiControllerBase
{
    private const string KeyHeader = "Idempotency-Key";

    /// <summary>Hesaba para yatırır. Idempotency-Key zorunludur; aynı anahtar tekrar gelirse ilk sonuç döner.</summary>
    [HttpPost("deposit")]
    public async Task<IActionResult> Deposit(MoneyRequest request,
        [FromHeader(Name = KeyHeader)] string? key, CancellationToken ct) =>
        ToResponse(await operations.DepositAsync(request, key, Me, ct));

    /// <summary>Hesaptan para çeker. Bakiye yetersizse işlem Failed kaydedilir, bakiye değişmez.</summary>
    [HttpPost("withdraw")]
    public async Task<IActionResult> Withdraw(MoneyRequest request,
        [FromHeader(Name = KeyHeader)] string? key, CancellationToken ct) =>
        ToResponse(await operations.WithdrawAsync(request, key, Me, ct));

    /// <summary>Para transferi: gönderen hesaptan düşer, alıcı hesaba ekler. Asıl iş TransactionService'tedir.</summary>
    [HttpPost("transfer")]
    public async Task<IActionResult> Transfer(TransferRequest request,
        [FromHeader(Name = KeyHeader)] string? key, CancellationToken ct) =>
        ToResponse(await operations.TransferAsync(request, key, Me, ct));

    /// <summary>İşlem geçmişi. type, status, tarih ve minAmount/maxAmount ile filtrelenebilir.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<TransactionResponse>>> List(
        [FromQuery] TransactionQuery query, CancellationToken ct) =>
        Ok(await queries.ListAsync(query, Me, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TransactionResponse>> Get(Guid id, CancellationToken ct) =>
        Ok(await queries.GetAsync(id, Me, ct));

    // 201: yeni işlem, 200: tekrar gönderilen istek, 422: kaydedilmiş başarısız işlem.
    private IActionResult ToResponse(OperationResult result)
    {
        if (result.Replayed) Response.Headers["Idempotent-Replayed"] = "true";
        var status = result.Transaction.Status == TransactionStatus.Failed ? 422 : result.Replayed ? 200 : 201;
        return StatusCode(status, result.Transaction);
    }
}
