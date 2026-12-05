namespace Notifications.Api.Persistence;

// Bir hesabın (tenant + kullanıcı) bildirimleri en son ne zaman gördüğü; okunmamış sayısı bundan sonrakiler.
public class NotificationCursor(Guid tenantId, Guid userId, DateTime lastSeenAt)
{
    public Guid TenantId { get; private set; } = tenantId;
    public Guid UserId { get; private set; } = userId;
    public DateTime LastSeenAt { get; private set; } = lastSeenAt;

    public void MarkSeen(DateTime now) => LastSeenAt = now;
}
