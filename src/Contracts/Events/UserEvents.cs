namespace Contracts.Events;

public record TenantAccount(Guid TenantId, Guid UserId);

// Admin, tenant'a bir kullanıcı ekledi. ExistingAccounts: aynı email'in diğer tenant'lardaki hesapları;
// doluysa kişiye "bu şirkete eklendiniz" emaili gider ve açık ekranlarına bildirim düşer.
public record UserAddedToTenant(
    Guid UserId,
    string Email,
    string FullName,
    string TenantName,
    IReadOnlyList<string> Roles,
    IReadOnlyList<TenantAccount> ExistingAccounts) : IntegrationEvent;

// Admin kullanıcının rollerini değiştirdi. Token'daki roller eski kalır; kişiye tekrar giriş yapması bildirilir.
public record UserRolesChanged(Guid UserId, string TenantName, IReadOnlyList<string> Roles) : IntegrationEvent;
