using Expenses.Domain.Entities;

namespace Expenses.Application.Abstractions;

public interface IReceiptRepository : IRepository<Receipt>
{
    // Aynı fişin (DuplicateKey) eklendiği en eski talep; exceptExpenseId hariç.
    Task<Guid?> FindExpenseByDuplicateKeyAsync(string duplicateKey, Guid exceptExpenseId, CancellationToken ct = default);

    Task<bool> IsAttachedAsync(Guid receiptId, Guid exceptExpenseId, CancellationToken ct = default);
}
