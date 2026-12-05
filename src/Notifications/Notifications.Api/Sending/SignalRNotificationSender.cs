using Microsoft.AspNetCore.SignalR;
using Notifications.Api.Hubs;
using Notifications.Api.Persistence;

namespace Notifications.Api.Sending;

// Bildirimi açık HR/Admin ekranlarına anlık iletir. Email/SMS yerine geçen kanal; bildirim ayrıca DB'de saklanır.
public class SignalRNotificationSender(IHubContext<NotificationHub> hub, ILogger<SignalRNotificationSender> logger)
    : INotificationSender
{
    public async Task SendAsync(Notification notification, CancellationToken ct)
    {
        var group = notification.RecipientUserId is { } userId
            ? NotificationHub.UserGroup(notification.TenantId, userId)
            : NotificationHub.RoleGroup(notification.TenantId, notification.RecipientRole!);

        await hub.Clients.Group(group).SendAsync(NotificationHub.NotificationMethod, NotificationResponse.From(notification), ct);

        logger.LogInformation("Bildirim gönderildi: Grup={Group} Mesaj={Message}", group, notification.Message);
    }
}
