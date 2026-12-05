namespace Expenses.Application.Reports;

public record ApprovalReportQuery
{
    public int? Year { get; init; }
    public int? Month { get; init; }
}

public record UserTotalResponse(Guid UserId, string Name, int Count, decimal TotalTry);

// Ay: UTC takvim ayı. Tutarlar talebin gönderim anındaki TRY karşılığıdır.
public record ApprovalReportResponse(
    int Year,
    int Month,
    int MyCount,
    decimal MyTotalTry,
    IReadOnlyList<UserTotalResponse> ByApprover,
    IReadOnlyList<UserTotalResponse> ByEmployee);
