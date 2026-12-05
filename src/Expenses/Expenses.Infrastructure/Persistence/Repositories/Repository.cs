using Expenses.Application.Abstractions;
using Expenses.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Expenses.Infrastructure.Persistence.Repositories;

public class Repository<T>(AppDbContext db) : IRepository<T> where T : BaseEntity
{
    protected readonly AppDbContext Db = db;
    protected readonly DbSet<T> Set = db.Set<T>();

    public Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Set.FirstOrDefaultAsync(e => e.Id == id, ct);

    public void Add(T entity) => Set.Add(entity);

    // AppDbContext soft delete'e çevirir.
    public void Remove(T entity) => Set.Remove(entity);
}
