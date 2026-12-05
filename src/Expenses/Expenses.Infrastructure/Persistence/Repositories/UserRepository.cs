using Expenses.Application.Abstractions;
using Expenses.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Expenses.Infrastructure.Persistence.Repositories;

public class UserRepository(AppDbContext db) : Repository<User>(db), IUserRepository
{
    public Task<List<UserMembership>> FindAllByEmailAsync(string email, CancellationToken ct = default)
    {
        var normalizedEmail = User.NormalizeEmail(email);

        return (from user in Db.Users.IgnoreQueryFilters([AppDbContext.TenantFilter])
                join tenant in Db.Tenants on user.TenantId equals tenant.Id
                where user.Email == normalizedEmail
                orderby tenant.Name
                select new UserMembership(user, tenant))
            .ToListAsync(ct);
    }

    public Task<List<User>> ListAsync(CancellationToken ct = default)
        => Set.OrderBy(u => u.Email).ToListAsync(ct);

    public Task<Dictionary<Guid, string>> GetNamesAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var idList = ids.Distinct().ToList();
        return Set.IgnoreQueryFilters([AppDbContext.SoftDeleteFilter])
            .Where(u => idList.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
    }
}
