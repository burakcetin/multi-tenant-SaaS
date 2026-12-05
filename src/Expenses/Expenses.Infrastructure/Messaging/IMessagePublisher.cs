namespace Expenses.Infrastructure.Messaging;

public interface IMessagePublisher
{
    Task PublishAsync(string routingKey, string payload, Guid messageId, string? correlationId, CancellationToken ct = default);
}
