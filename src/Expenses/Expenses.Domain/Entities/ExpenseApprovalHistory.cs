using Expenses.Domain.Common;
using Expenses.Domain.Enums;

namespace Expenses.Domain.Entities;

public class ExpenseApprovalHistory : TenantEntity
{
    private ExpenseApprovalHistory() { }

    internal ExpenseApprovalHistory(
        Guid tenantId, Guid expenseId, Guid approverId,
        int stepNo, Role role, ApprovalDecision decision, string? reason, DateTime decidedAt)
    {
        TenantId = tenantId;
        ExpenseId = expenseId;
        ApproverId = approverId;
        StepNo = stepNo;
        Role = role;
        Decision = decision;
        Reason = reason;
        DecidedAt = decidedAt;
    }

    public Guid ExpenseId { get; private set; }
    public Guid ApproverId { get; private set; }
    public int StepNo { get; private set; }
    public Role Role { get; private set; }
    public ApprovalDecision Decision { get; private set; }
    public string? Reason { get; private set; }
    public DateTime DecidedAt { get; private set; }
}
