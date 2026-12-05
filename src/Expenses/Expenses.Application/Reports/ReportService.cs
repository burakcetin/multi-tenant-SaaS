using Expenses.Application.Abstractions;
using Expenses.Application.Common;

namespace Expenses.Application.Reports;

public class ReportService(IExpenseRepository expenses, IUserRepository users, ICurrentUser currentUser)
{
    // Ay verilmezse içinde bulunulan ay. Onaylayan bazında her onay adımı ayrı sayılır:
    // iki adımlı 10.000 TL'lik talep hem HR'ın hem Admin'in toplamına girer.
    public async Task<ApprovalReportResponse> GetApprovalReportAsync(ApprovalReportQuery query, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var year = query.Year ?? now.Year;
        var month = query.Month ?? now.Month;
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
            throw new BusinessRuleException("Geçersiz yıl veya ay.");

        var from = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddMonths(1);

        var byApprover = await expenses.GetApprovalsByApproverAsync(from, to, ct);
        var byEmployee = await expenses.GetApprovedByEmployeeAsync(from, to, ct);
        var names = await users.GetNamesAsync(byApprover.Concat(byEmployee).Select(t => t.UserId), ct);

        var mine = byApprover.FirstOrDefault(t => t.UserId == currentUser.UserId);

        return new ApprovalReportResponse(year, month, mine?.Count ?? 0, mine?.TotalTry ?? 0,
            ToResponse(byApprover, names), ToResponse(byEmployee, names));
    }

    private static List<UserTotalResponse> ToResponse(IEnumerable<UserTotal> totals, Dictionary<Guid, string> names)
        => totals
            .OrderByDescending(t => t.TotalTry)
            .Select(t => new UserTotalResponse(t.UserId, names.GetValueOrDefault(t.UserId) ?? "(bilinmeyen kullanıcı)", t.Count, t.TotalTry))
            .ToList();
}
