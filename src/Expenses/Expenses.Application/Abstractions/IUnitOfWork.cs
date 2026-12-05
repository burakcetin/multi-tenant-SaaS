namespace Expenses.Application.Abstractions;

// SaveChanges tek bir DB transaction'ıdır; outbox mesajları da aynı çağrıda yazılır.
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
