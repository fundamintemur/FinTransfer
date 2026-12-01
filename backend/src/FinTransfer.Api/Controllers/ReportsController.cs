using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/reports")]
[ApiExplorerSettings(GroupName = "Reports")]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportService _reports;

    public ReportsController(IReportService reports)
    {
        _reports = reports;
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(ReportSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReportSummaryResponse>> Summary([FromQuery] ReportQuery query, CancellationToken cancellationToken)
    {
        return Ok(await _reports.SummaryAsync(query, cancellationToken));
    }

    [HttpGet("periods")]
    [ProducesResponseType(typeof(IReadOnlyList<PeriodBucketResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<PeriodBucketResponse>>> Periods(
        [FromQuery] PeriodReportQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _reports.PeriodsAsync(query, cancellationToken));
    }

    [HttpGet("accounts")]
    [ProducesResponseType(typeof(IReadOnlyList<AccountMovementResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<AccountMovementResponse>>> Accounts(
        [FromQuery] ReportQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _reports.AccountMovementsAsync(query, cancellationToken));
    }
}
