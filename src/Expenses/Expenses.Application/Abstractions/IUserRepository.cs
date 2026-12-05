using Expenses.Domain.Entities;

namespace Expenses.Application.Abstractions;

// Bir kullanıcı hesabı ve ait olduğu tenant.
public record UserMembership(User User, Tenant Tenant);

public interface IUserRepository : IRepository<User>
{
    // Login ve tenant değiştirmede tenant henüz belli değil; tenant filtresi kapalı, soft delete filtresi açık.
    Task<List<UserMembership>> FindAllByEmailAsync(string email, CancellationToken ct = default);

    Task<List<User>> ListAsync(CancellationToken ct = default);

    // Listelerde ad göstermek için; silinmiş kullanıcılar da dahil (geçmiş kayıtlarda adı görünsün).
    Task<Dictionary<Guid, string>> GetNamesAsync(IEnumerable<Guid> ids, CancellationToken ct = default);
}
