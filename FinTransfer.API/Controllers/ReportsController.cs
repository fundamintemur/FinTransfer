using FinTransfer.API.DTOs;
using FinTransfer.API.Helpers;
using FinTransfer.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.API.Controllers;

// Günlük / haftalık / aylık özet raporlar. Transfer iki kez sayılmaz; kapsam içi transferler "iç hacme" yazılır.
[Route("api/reports")]
public class ReportsController(ReportService reports) : ApiControllerBase
{
    [HttpGet("daily")]
    public Task<PeriodReportResponse> Daily([FromQuery] DateOnly? date, CancellationToken ct) =>
        reports.PeriodAsync(PeriodKind.Daily, date ?? reports.Today(), Me, ct);

    [HttpGet("weekly")]
    public Task<PeriodReportResponse> Weekly([FromQuery] DateOnly? date, CancellationToken ct) =>
        reports.PeriodAsync(PeriodKind.Weekly, date ?? reports.Today(), Me, ct);

    // "month" proje şartnamesindeki yol; "monthly" diğer rapor adlarıyla tutarlı olsun diye de kabul edilir.
    [HttpGet("month")]
    [HttpGet("monthly")]
    public Task<PeriodReportResponse> Monthly([FromQuery] DateOnly? date, CancellationToken ct) =>
        reports.PeriodAsync(PeriodKind.Monthly, date ?? reports.Today(), Me, ct);

    [HttpGet("accounts/{accountId:guid}")]
    public Task<AccountReportResponse> Account(Guid accountId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        CancellationToken ct)
    {
        var end = to ?? reports.Today();
        return reports.AccountAsync(accountId, from ?? new DateOnly(end.Year, end.Month, 1), end, Me, ct);
    }
}
