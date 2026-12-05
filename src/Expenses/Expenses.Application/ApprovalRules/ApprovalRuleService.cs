using Expenses.Application.Abstractions;
using Expenses.Application.Common;
using Expenses.Domain.Entities;
using FluentValidation;

namespace Expenses.Application.ApprovalRules;

// Tenant'ın onay kuralları. 0 eşikli temel kural her zaman var olmalı; yoksa küçük tutarlar onaya gönderilemez.
public class ApprovalRuleService(
    IApprovalRuleRepository rules,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<ApprovalRuleRequest> validator)
{
    public async Task<IReadOnlyList<ApprovalRuleResponse>> ListAsync(CancellationToken ct = default)
        => (await rules.ListAsync(ct)).Select(ApprovalRuleResponse.From).ToList();

    public async Task<ApprovalRuleResponse> CreateAsync(ApprovalRuleRequest request, CancellationToken ct = default)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        await EnsureThresholdFreeAsync(request.ThresholdTry, null, ct);

        var rule = new ApprovalRule(currentUser.TenantId!.Value, request.ThresholdTry, request.Steps);
        rules.Add(rule);
        await unitOfWork.SaveChangesAsync(ct);

        return ApprovalRuleResponse.From(rule);
    }

    public async Task<ApprovalRuleResponse> UpdateAsync(Guid id, ApprovalRuleRequest request, CancellationToken ct = default)
    {
        await validator.ValidateAndThrowAsync(request, ct);

        var rule = await GetAsync(id, ct);
        if (rule.IsBaseRule && request.ThresholdTry != 0)
            throw new BusinessRuleException("Temel kuralın (0 TL) eşiği değiştirilemez; sadece adımları düzenlenebilir.");

        await EnsureThresholdFreeAsync(request.ThresholdTry, id, ct);

        rule.Update(request.ThresholdTry, request.Steps);
        await unitOfWork.SaveChangesAsync(ct);

        return ApprovalRuleResponse.From(rule);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var rule = await GetAsync(id, ct);
        if (rule.IsBaseRule)
            throw new BusinessRuleException("Temel kural (0 TL) silinemez.");

        rules.Remove(rule);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task EnsureThresholdFreeAsync(decimal thresholdTry, Guid? excludeId, CancellationToken ct)
    {
        if (await rules.ThresholdExistsAsync(thresholdTry, excludeId, ct))
            throw new ConflictException("Bu eşik için zaten bir kural var.");
    }

    private async Task<ApprovalRule> GetAsync(Guid id, CancellationToken ct)
        => await rules.GetByIdAsync(id, ct) ?? throw new NotFoundException("Onay kuralı bulunamadı.");
}
