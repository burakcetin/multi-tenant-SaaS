using Expenses.Application.Abstractions;
using Expenses.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Expenses.Infrastructure.Persistence.Repositories;

public class ApprovalRuleRepository(AppDbContext db) : Repository<ApprovalRule>(db), IApprovalRuleRepository
{
    public Task<List<ApprovalRule>> ListAsync(CancellationToken ct = default)
        => Set.OrderBy(r => r.ThresholdTry).ToListAsync(ct);

    public Task<bool> ThresholdExistsAsync(decimal thresholdTry, Guid? excludeId, CancellationToken ct = default)
        => Set.AnyAsync(r => r.ThresholdTry == thresholdTry && r.Id != excludeId, ct);
}
