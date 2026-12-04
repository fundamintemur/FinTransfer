using FinTransfer.API.DTOs;
using FinTransfer.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.API.Controllers;

[Route("api/customers")]
public class CustomersController(CustomerService customers, AccountService accounts) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<CustomerResponse>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await customers.ListAsync(page, pageSize, Me, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CustomerResponse>> Get(Guid id, CancellationToken ct) =>
        Ok(await customers.GetAsync(id, Me, ct));

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<CustomerResponse>> Create(CustomerRequest customerRequest, CancellationToken ct)
    {
        var created = await customers.CreateAsync(customerRequest, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CustomerResponse>> Update(Guid id, CustomerRequest customerRequest, CancellationToken ct) =>
        Ok(await customers.UpdateAsync(id, customerRequest, Me, ct));

    [HttpGet("{id:guid}/accounts")]
    public async Task<ActionResult<List<AccountResponse>>> Accounts(Guid id, CancellationToken ct)
    {
        await customers.EnsureAccessAsync(id, Me, ct);
        return Ok(await accounts.ListAsync(id, Me, ct));
    }
}
