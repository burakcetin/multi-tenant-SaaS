using Expenses.Domain.Enums;

namespace Expenses.Application.Abstractions;

public interface ICurrentUser
{
    Guid? UserId { get; }
    Guid? TenantId { get; }
    string? Email { get; }
    IReadOnlyCollection<Guid> AvailableTenantIds { get; }
    IReadOnlyCollection<Role> Roles { get; }
    bool IsInRole(Role role);
}
