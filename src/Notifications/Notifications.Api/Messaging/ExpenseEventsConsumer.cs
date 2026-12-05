using System.Diagnostics;
using System.Text;
using Contracts.Correlation;
using Contracts.Events;
using Microsoft.Extensions.Options;
using Notifications.Api.Handlers;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Notifications.Api.Messaging;

public class ExpenseEventsConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<ExpenseEventsConsumer> logger) : BackgroundService
{
    public const string Queue = "notifications.expense-events";
    public const string ActivitySourceName = "Notifications.Consumer";
    private static readonly ActivitySource Tracer = new(ActivitySourceName);
    private const string DeadLetterExchange = "notifications.dlx";
    private const string DeadLetterQueue = "notifications.expense-events.dlq";
    private const ushort PrefetchCount = 10;

    private IConnection? _connection;
    private IChannel? _channel;
    private CancellationToken _stoppingToken;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stoppingToken = stoppingToken;
        _connection = await ConnectAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await DeclareTopologyAsync(_channel, stoppingToken);
        await _channel.BasicQosAsync(0, PrefetchCount, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += OnReceivedAsync;
        await _channel.BasicConsumeAsync(Queue, autoAck: false, consumer, stoppingToken);

        logger.LogInformation("{Queue} dinleniyor.", Queue);
    }

    private async Task OnReceivedAsync(object sender, BasicDeliverEventArgs args)
    {
        // Yayınlayan tarafın trace'i mesaj header'ından (traceparent) okunur; işleme aynı trace'in devamı olur.
        using var activity = Tracer.StartActivity(
            $"process {args.RoutingKey}", ActivityKind.Consumer, RabbitMQActivitySource.ContextExtractor(args.BasicProperties));

        var correlationId = args.BasicProperties.CorrelationId ?? Guid.NewGuid().ToString("N");
        CorrelationContext.Current = correlationId;
        using var logScope = logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId });

        try
        {
            var payload = Encoding.UTF8.GetString(args.Body.Span);

            using var scope = scopeFactory.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<ExpenseEventHandler>();
            await handler.HandleAsync(args.RoutingKey, payload, _stoppingToken);

            await _channel!.BasicAckAsync(args.DeliveryTag, multiple: false);
        }
        catch (Exception ex)
        {
            // Geçici HTTP hataları handler içinde tolere edilir; buraya düşen hata kalıcıdır, mesaj DLQ'ya gider.
            logger.LogError(ex, "Mesaj işlenemedi, DLQ'ya gönderiliyor: {MessageId}", args.BasicProperties.MessageId);
            await _channel!.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false);
        }
    }

    private static async Task DeclareTopologyAsync(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(ExpenseEventRouting.Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);

        await channel.ExchangeDeclareAsync(DeadLetterExchange, ExchangeType.Fanout, durable: true, cancellationToken: ct);
        await channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await channel.QueueBindAsync(DeadLetterQueue, DeadLetterExchange, routingKey: "", cancellationToken: ct);

        await channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-dead-letter-exchange"] = DeadLetterExchange },
            cancellationToken: ct);
        await channel.QueueBindAsync(Queue, ExpenseEventRouting.Exchange, routingKey: "expense.*", cancellationToken: ct);
    }

    // RabbitMQ servisten geç ayağa kalkabilir.
    private async Task<IConnection> ConnectAsync(CancellationToken ct)
    {
        var o = options.Value;
        var factory = new ConnectionFactory { HostName = o.Host, Port = o.Port, UserName = o.User, Password = o.Password };

        while (true)
        {
            try
            {
                return await factory.CreateConnectionAsync(ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "RabbitMQ bağlantısı kurulamadı, 5 sn sonra tekrar denenecek.");
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
    }
}
