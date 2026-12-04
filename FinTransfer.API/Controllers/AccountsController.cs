using FinTransfer.API.DTOs;
using FinTransfer.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.API.Controllers;

[Route("api/accounts")]
public class AccountsController(AccountService accounts) : ApiControllerBase
{
    /// <summary>Hesapları listeler. Müşteri yalnız kendininkileri, Admin herkesi görür.</summary>
    [HttpGet]
    public async Task<ActionResult<List<AccountResponse>>> List(CancellationToken ct) =>
        Ok(await accounts.ListAsync(null, Me, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AccountResponse>> Get(Guid id, CancellationToken ct) =>
        Ok(await accounts.GetAsync(id, Me, ct));

    /// <summary>Yeni hesap açar (bakiyesi 0). Müşteri kendi adına, Admin başka müşteri adına da açabilir.</summary>
    [HttpPost]
    public async Task<ActionResult<AccountResponse>> Create(CreateAccountRequest request, CancellationToken ct)
    {
        var created = await accounts.CreateAsync(request, Me, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Hesabın anlık bakiyesini döner; para hareketi yapmaz.</summary>
    [HttpGet("{id:guid}/balance")]
    public async Task<ActionResult<BalanceResponse>> Balance(Guid id, CancellationToken ct)
    {
        var a = await accounts.GetAsync(id, Me, ct);
        return Ok(new BalanceResponse(a.Id, a.AccountNumber, a.Currency, a.Balance, DateTime.UtcNow));
    }

    // Yalnızca Admin: hesabı aktif/pasif yapar. Pasif hesaba yatırma, çekme ve transfer kabul edilmez.
    // Yöneticinin pasife aldığı hesabı müşteri kendisi açamamalı.
    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<AccountResponse>> SetStatus(Guid id, AccountStatusRequest request, CancellationToken ct) =>
        Ok(await accounts.SetStatusAsync(id, request.IsActive!.Value, Me, ct));
}
