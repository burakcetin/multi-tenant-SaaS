namespace Notifications.Api.Auth;

// Expense Service'in ürettiği JWT ile aynı claim isimleri.
public static class ClaimNames
{
    public const string UserId = "sub";
    public const string TenantId = "tenant_id";
    public const string Role = "role";
    public const string Membership = "membership";
}
