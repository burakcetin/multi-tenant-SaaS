using Contracts.Events;

namespace Expenses.Application.Abstractions;

// Event'i aynı SaveChanges içinde outbox tablosuna yazar; RabbitMQ'ya arka planda gönderilir.
public interface IOutbox
{
    void Add(IntegrationEvent integrationEvent);
}
