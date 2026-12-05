namespace Expenses.Application.Abstractions;

public static class AppClaims
{
    public const string UserId = "sub";
    public const string TenantId = "tenant_id";
    public const string Role = "role";
    public const string Email = "email";

    // Login'de şifresi doğrulanan her hesap için bir claim: "{tenantId}:{userId}:{rol1,rol2}".
    // Tenant değiştirme sadece bunlar arasında yapılabilir; Notification Service okunmamış sayılarını bunlarla hesaplar.
    public const string Membership = "membership";
}
