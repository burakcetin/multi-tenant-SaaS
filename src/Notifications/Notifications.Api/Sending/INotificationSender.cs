using Notifications.Api.Persistence;

namespace Notifications.Api.Sending;

public interface INotificationSender
{
    Task SendAsync(Notification notification, CancellationToken ct);
}
