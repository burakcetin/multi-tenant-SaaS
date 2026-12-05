using Contracts.Correlation;
using Contracts.Events;
using Expenses.Application.Abstractions;
using Expenses.Infrastructure.Persistence;

namespace Expenses.Infrastructure.Outbox;

public class OutboxWriter(AppDbContext db) : IOutbox
{
    public void Add(IntegrationEvent integrationEvent)
        => db.OutboxMessages.Add(OutboxMessage.From(integrationEvent, CorrelationContext.Current));
}
