using Expenses.Domain.Entities;
using Expenses.Domain.Enums;

namespace Expenses.Application.Expenses;

// Enum'lar nullable: alan gönderilmezse varsayılan değere düşmek yerine validasyona takılır.
// ReceiptId: POST /api/receipts ile yüklenen fiş (opsiyonel).
public record ExpenseRequest(ExpenseCategory? Category, decimal Amount, Currency? Currency, string Description, Guid? ReceiptId = null);

public record RejectExpenseRequest(string Reason);

public record ExpenseQuery
{
    public ExpenseStatus? Status { get; init; }
    public ExpenseCategory? Category { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }

    // HR/Admin: sadece benim onay verdiğim (herhangi bir adımda) talepler.
    public bool ApprovedByMe { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public record ExpenseResponse(
    Guid Id,
    Guid EmployeeId,
    ExpenseCategory Category,
    decimal Amount,
    Currency Currency,
    decimal? ExchangeRate,
    DateOnly? ExchangeRateDate,
    decimal? AmountInTry,
    string Description,
    ExpenseStatus Status,
    IReadOnlyList<Role> ApprovalSteps,
    int CurrentStep,
    Role? CurrentApproverRole,
    string? RejectionReason,
    Guid? ReceiptId,
    Guid? DuplicateReceiptExpenseId,
    DateTime CreatedAt,
    DateTime? SubmittedAt,
    string? EmployeeName)
{
    public static ExpenseResponse From(Expense e) => From(e, null);

    public static ExpenseResponse From(Expense e, string? employeeName) => new(
        e.Id, e.EmployeeId, e.Category, e.Amount, e.Currency, e.ExchangeRate, e.ExchangeRateDate, e.AmountInTry, e.Description,
        e.Status, e.ApprovalSteps, e.CurrentStep, e.CurrentApproverRole, e.RejectionReason, e.ReceiptId, e.DuplicateReceiptExpenseId,
        e.CreatedAt, e.SubmittedAt, employeeName);
}

public record ApprovalResponse(int StepNo, Role Role, ApprovalDecision Decision, Guid ApproverId, string? Reason, DateTime DecidedAt);

public record ExpenseDetailResponse(ExpenseResponse Expense, IReadOnlyList<ApprovalResponse> Approvals)
{
    public static ExpenseDetailResponse From(Expense e) => new(
        ExpenseResponse.From(e),
        e.Approvals
            .OrderBy(a => a.StepNo)
            .Select(a => new ApprovalResponse(a.StepNo, a.Role, a.Decision, a.ApproverId, a.Reason, a.DecidedAt))
            .ToList());
}
