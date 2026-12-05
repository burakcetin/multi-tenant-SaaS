using Expenses.Api.Auth;
using Expenses.Application.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expenses.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = RoleNames.HrOrAdmin)]
public class ReportsController(ReportService reportService) : ControllerBase
{
    // Aylık onay özeti: benim onayladıklarım, onaylayan bazında ve personel bazında toplamlar.
    [HttpGet("approvals")]
    public Task<ApprovalReportResponse> Approvals([FromQuery] ApprovalReportQuery query, CancellationToken ct)
        => reportService.GetApprovalReportAsync(query, ct);
}
