namespace Notifications.Api.Persistence;

// Idempotency: aynı event ikinci kez gelirse işlenmez.
public class ProcessedMessage(Guid messageId, DateTime processedAt)
{
    public Guid MessageId { get; private set; } = messageId;
    public DateTime ProcessedAt { get; private set; } = processedAt;
}
