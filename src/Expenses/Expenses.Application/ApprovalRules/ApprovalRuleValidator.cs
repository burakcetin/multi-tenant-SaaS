using Expenses.Domain.Enums;
using FluentValidation;

namespace Expenses.Application.ApprovalRules;

public class ApprovalRuleRequestValidator : AbstractValidator<ApprovalRuleRequest>
{
    public ApprovalRuleRequestValidator()
    {
        RuleFor(x => x.ThresholdTry).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Steps).NotEmpty();
        RuleForEach(x => x.Steps).IsInEnum().NotEqual(Role.Personnel).WithMessage("Personel rolü onay adımı olamaz.");
    }
}
