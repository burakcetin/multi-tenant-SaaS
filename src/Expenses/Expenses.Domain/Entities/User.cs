using Expenses.Domain.Common;
using Expenses.Domain.Enums;

namespace Expenses.Domain.Entities;

public class User : TenantEntity
{
    private User() { }

    public User(Guid tenantId, string email, string fullName, IEnumerable<Role> roles)
    {
        TenantId = tenantId;
        Email = NormalizeEmail(email);
        FullName = fullName;
        Roles = roles.Distinct().ToList();
    }

    public string Email { get; private set; } = null!;
    public string FullName { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public List<Role> Roles { get; private set; } = [];

    public bool HasRole(Role role) => Roles.Contains(role);

    public void SetPasswordHash(string passwordHash) => PasswordHash = passwordHash;

    public void SetRoles(IEnumerable<Role> roles) => Roles = roles.Distinct().ToList();

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
