namespace Contracts.Correlation;

// HTTP isteği -> outbox -> RabbitMQ -> consumer -> HTTP çağrısı boyunca taşınan correlation id.
public static class CorrelationContext
{
    public const string HeaderName = "X-Correlation-Id";
    public const int MaxLength = 100;

    private static readonly AsyncLocal<string?> CurrentValue = new();

    public static string? Current
    {
        get => CurrentValue.Value;
        set => CurrentValue.Value = value;
    }
}
