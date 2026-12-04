using FinTransfer.API.DTOs;
using FinTransfer.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.API.Controllers;

[Route("api/accounts")]
public class AccountsController(AccountService accounts) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AccountResponse>>> List(CancellationToken ct) =>
        Ok(await accounts.ListAsync(null, Me, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AccountResponse>> Get(Guid id, CancellationToken ct) =>
        Ok(await accounts.GetAsync(id, Me, ct));

    [HttpPost]
    public async Task<ActionResult<AccountResponse>> Create(CreateAccountRequest accountRequest, CancellationToken ct)
    {
        var created = await accounts.CreateAsync(accountRequest, Me, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet("{id:guid}/balance")]
    public async Task<ActionResult<BalanceResponse>> Balance(Guid id, CancellationToken ct)
    {
        var account = await accounts.GetAsync(id, Me, ct);
        return Ok(new BalanceResponse(account.Id, account.AccountNumber, account.Currency, account.Balance, DateTime.UtcNow));
    }

    // Yöneticinin pasife aldığı hesabı müşteri kendisi açamasın diye yalnızca Admin değiştirebilir.
    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<AccountResponse>> SetStatus(Guid id, AccountStatusRequest statusRequest, CancellationToken ct) =>
        Ok(await accounts.SetStatusAsync(id, statusRequest.IsActive!.Value, Me, ct));
}
