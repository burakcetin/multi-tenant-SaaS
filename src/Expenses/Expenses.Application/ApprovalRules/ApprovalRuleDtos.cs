using Expenses.Domain.Entities;
using Expenses.Domain.Enums;

namespace Expenses.Application.ApprovalRules;

public record ApprovalRuleRequest(decimal ThresholdTry, List<Role> Steps);

public record ApprovalRuleResponse(Guid Id, decimal ThresholdTry, IReadOnlyList<Role> Steps)
{
    public static ApprovalRuleResponse From(ApprovalRule rule) => new(rule.Id, rule.ThresholdTry, rule.Steps);
}
