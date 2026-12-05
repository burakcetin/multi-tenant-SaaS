using System.Text;
using Contracts.Events;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Expenses.Infrastructure.Messaging;

public sealed class RabbitMqPublisher(IOptions<RabbitMqOptions> options) : IMessagePublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(string routingKey, string payload, Guid messageId, string? correlationId, CancellationToken ct = default)
    {
        var channel = await GetChannelAsync(ct);

        var properties = new BasicProperties
        {
            MessageId = messageId.ToString(),
            CorrelationId = correlationId,
            ContentType = "application/json",
            Type = routingKey,
            DeliveryMode = DeliveryModes.Persistent
        };

        // Publisher confirm açık: broker onaylamazsa exception fırlar ve mesaj outbox'ta kalır.
        await channel.BasicPublishAsync(
            ExpenseEventRouting.Exchange, routingKey, mandatory: false, properties, Encoding.UTF8.GetBytes(payload), ct);
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true })
            return _channel;

        await _lock.WaitAsync(ct);
        try
        {
            if (_channel is { IsOpen: true })
                return _channel;

            if (_connection is not { IsOpen: true })
            {
                var o = options.Value;
                var factory = new ConnectionFactory { HostName = o.Host, Port = o.Port, UserName = o.User, Password = o.Password };
                _connection = await factory.CreateConnectionAsync(ct);
            }

            _channel = await _connection.CreateChannelAsync(
                new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);

            await _channel.ExchangeDeclareAsync(ExpenseEventRouting.Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);

            return _channel;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        _lock.Dispose();
    }
}
