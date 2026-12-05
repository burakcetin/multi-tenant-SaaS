namespace Notifications.Api.Persistence;

public record NotificationResponse(Guid Id, Guid? ExpenseId, string Type, string Message, DateTime CreatedAt)
{
    public static NotificationResponse From(Notification n) => new(n.Id, n.ExpenseId, n.Type, n.Message, n.CreatedAt);
}
