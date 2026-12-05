using System.Diagnostics;
using Expenses.Infrastructure.Messaging;
using Expenses.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Expenses.Infrastructure.Outbox;

public class OutboxDispatcher(
    IServiceScopeFactory scopeFactory,
    IMessagePublisher publisher,
    ILogger<OutboxDispatcher> logger) : BackgroundService
{
    public const string ActivitySourceName = "Expenses.Outbox";
    private static readonly ActivitySource Tracer = new(ActivitySourceName);

    private const int BatchSize = 20;
    private const int MaxAttempts = 5;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);

        do
        {
            try
            {
                await DispatchBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Outbox gönderimi başarısız.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DispatchBatchAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // SKIP LOCKED: birden fazla instance çalışırsa aynı mesajı iki kez almazlar.
        // Schema adı FromSql'de parametre olamayacağı için sabit yazıldı (AppDbContext.Schema).
        var messages = await db.OutboxMessages
            .FromSql($"""
                SELECT * FROM "expenses"."OutboxMessages"
                WHERE "ProcessedAt" IS NULL AND "Attempts" < {MaxAttempts}
                ORDER BY "OccurredAt"
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(ct);

        foreach (var message in messages)
        {
            // İstek çoktan bitti; trace, outbox kaydındaki traceparent'tan devam eder ve RabbitMQ yayını bu span'in altına düşer.
            ActivityContext.TryParse(message.TraceParent, null, out var parent);
            using var activity = Tracer.StartActivity("outbox publish", ActivityKind.Internal, parent);

            try
            {
                await publisher.PublishAsync(message.Type, message.Payload, message.Id, message.CorrelationId, ct);
                message.MarkProcessed(DateTime.UtcNow);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.MarkFailed(ex.Message);
                logger.LogWarning(ex, "Outbox mesajı gönderilemedi: {MessageId} ({Attempts}. deneme)", message.Id, message.Attempts);
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
