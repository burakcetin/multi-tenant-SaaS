using Expenses.Application.Abstractions;
using Expenses.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Expenses.Infrastructure.Persistence.Repositories;

public class ReceiptRepository(AppDbContext db) : Repository<Receipt>(db), IReceiptRepository
{
    // Tenant ve soft delete filtreleri geçerli: silinmiş talepler ve diğer tenant'lar dikkate alınmaz.
    public Task<Guid?> FindExpenseByDuplicateKeyAsync(string duplicateKey, Guid exceptExpenseId, CancellationToken ct = default)
        => Db.Expenses
            .Where(e => e.Id != exceptExpenseId && Set.Any(r => r.Id == e.ReceiptId && r.DuplicateKey == duplicateKey))
            .OrderBy(e => e.CreatedAt)
            .Select(e => (Guid?)e.Id)
            .FirstOrDefaultAsync(ct);

    public Task<bool> IsAttachedAsync(Guid receiptId, Guid exceptExpenseId, CancellationToken ct = default)
        => Db.Expenses.AnyAsync(e => e.ReceiptId == receiptId && e.Id != exceptExpenseId, ct);
}
