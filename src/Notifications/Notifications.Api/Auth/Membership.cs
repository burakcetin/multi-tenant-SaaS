using System.Security.Claims;

namespace Notifications.Api.Auth;

// Token'daki imzalı "membership" claim'i: kullanıcının şifresi doğrulanmış hesaplarından biri.
public record Membership(Guid TenantId, Guid UserId, IReadOnlyList<string> Roles)
{
    public static IReadOnlyList<Membership> FromClaims(ClaimsPrincipal user)
        => user.FindAll(ClaimNames.Membership).Select(c => Parse(c.Value)).OfType<Membership>().ToList();

    private static Membership? Parse(string value)
    {
        var parts = value.Split(':');
        if (parts.Length != 3 || !Guid.TryParse(parts[0], out var tenantId) || !Guid.TryParse(parts[1], out var userId))
            return null;

        return new Membership(tenantId, userId, parts[2].Split(',', StringSplitOptions.RemoveEmptyEntries));
    }
}
