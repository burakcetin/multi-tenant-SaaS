using Expenses.Domain.Entities;

namespace Expenses.Application.Abstractions;

public interface IApprovalRuleRepository : IRepository<ApprovalRule>
{
    Task<List<ApprovalRule>> ListAsync(CancellationToken ct = default);
    Task<bool> ThresholdExistsAsync(decimal thresholdTry, Guid? excludeId, CancellationToken ct = default);
}
