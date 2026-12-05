using System.Security.Claims;
using Expenses.Application.Abstractions;
using Expenses.Domain.Enums;

namespace Expenses.Api.Auth;

public class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public Guid? UserId => ParseGuid(AppClaims.UserId);
    public Guid? TenantId => ParseGuid(AppClaims.TenantId);
    public string? Email => Principal?.FindFirst(AppClaims.Email)?.Value;

    public IReadOnlyCollection<Guid> AvailableTenantIds =>
        Principal?.FindAll(AppClaims.Membership)
            .Select(c => Guid.TryParse(c.Value.Split(':')[0], out var id) ? id : (Guid?)null)
            .OfType<Guid>()
            .ToList() ?? [];

    public IReadOnlyCollection<Role> Roles =>
        Principal?.FindAll(AppClaims.Role)
            .Select(c => Enum.TryParse<Role>(c.Value, out var role) ? role : (Role?)null)
            .OfType<Role>()
            .ToList() ?? [];

    public bool IsInRole(Role role) => Roles.Contains(role);

    private Guid? ParseGuid(string claimType)
        => Guid.TryParse(Principal?.FindFirst(claimType)?.Value, out var id) ? id : null;
}
