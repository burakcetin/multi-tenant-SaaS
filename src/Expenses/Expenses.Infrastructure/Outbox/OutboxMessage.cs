using System.Diagnostics;
using System.Text.Json;
using Contracts.Events;

namespace Expenses.Infrastructure.Outbox;

// Altyapı kaydı: tenant/soft delete filter'larına tabi değildir, dispatcher tüm tenant'ları işler.
public class OutboxMessage
{
    private const int MaxErrorLength = 2000;

    private OutboxMessage() { }

    public Guid Id { get; private set; }
    public string Type { get; private set; } = null!;
    public string Payload { get; private set; } = null!;
    public DateTime OccurredAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }
    public string? CorrelationId { get; private set; }

    // Mesajı üreten isteğin trace bilgisi (W3C traceparent). Dispatcher yayınlarken trace'e buradan devam eder.
    public string? TraceParent { get; private set; }

    public static OutboxMessage From(IntegrationEvent integrationEvent, string? correlationId) => new()
    {
        Id = integrationEvent.EventId,
        Type = ExpenseEventRouting.RoutingKeyFor(integrationEvent),
        Payload = JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType(), JsonSerializerOptions.Web),
        OccurredAt = integrationEvent.OccurredAt,
        CorrelationId = correlationId,
        TraceParent = Activity.Current?.Id
    };

    public void MarkProcessed(DateTime now) => ProcessedAt = now;

    public void MarkFailed(string error)
    {
        Attempts++;
        LastError = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
    }
}
