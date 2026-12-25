using System.Text;
using System.Text.Json;
using Library.Contracts.Events;
using Library.Contracts.Messaging;
using Library.Contracts.Serialization;
using RabbitMQ.Client;

namespace Library.Worker.Services;

public interface IWorkerEventPublisher
{
    Task PublishDomainEventAsync(ReservationDomainEvent evt, CancellationToken ct = default);
}

public sealed class WorkerEventPublisher : IWorkerEventPublisher, IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = LibraryJsonOptions.Default;

    private readonly IConfiguration _config;
    private readonly ILogger<WorkerEventPublisher> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public WorkerEventPublisher(IConfiguration config, ILogger<WorkerEventPublisher> logger)
    {
        _config = config;
        _logger = logger;
    }

    private async Task EnsureChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true } && _connection is { IsOpen: true })
        {
            return;
        }

        if (_channel is not null) { try { _channel.Dispose(); } catch { } _channel = null; }
        if (_connection is not null) { try { _connection.Dispose(); } catch { } _connection = null; }

        var host = _config["RabbitMQ:HostName"] ?? "localhost";
        var port = int.TryParse(_config["RabbitMQ:Port"], out var p) ? p : 5672;
        var user = _config["RabbitMQ:UserName"] ?? "guest";
        var pass = _config["RabbitMQ:Password"] ?? "guest";

        var factory = new ConnectionFactory
        {
            HostName = host,
            Port = port,
            UserName = user,
            Password = pass,
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };

        _connection = await factory.CreateConnectionAsync(ct);
        _channel = await _connection.CreateChannelAsync(cancellationToken: ct);

        await _channel.ExchangeDeclareAsync(
            exchange: RabbitMqTopology.DomainEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: ct);
    }

    public async Task PublishDomainEventAsync(ReservationDomainEvent evt, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            await EnsureChannelAsync(ct);

            var json = JsonSerializer.Serialize(evt, JsonOptions);
            var body = Encoding.UTF8.GetBytes(json);
            var props = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json",
                CorrelationId = evt.CorrelationId,
                MessageId = evt.EventId.ToString("N"),
                Type = evt.EventType,
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            };

            await _channel!.BasicPublishAsync(
                exchange: RabbitMqTopology.DomainEventsExchange,
                routingKey: evt.RoutingKey,
                mandatory: false,
                basicProperties: props,
                body: body,
                cancellationToken: ct);

            _logger.LogInformation(
                "[CorrelationId: {CorrelationId}] Worker published domain event {EventType} ({RoutingKey}) for Reservation {ReservationId}",
                evt.CorrelationId, evt.EventType, evt.RoutingKey, evt.ReservationId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish worker domain event {EventType}", evt.EventType);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_channel is not null)
            {
                await _channel.CloseAsync();
                _channel.Dispose();
            }
            if (_connection is not null)
            {
                await _connection.CloseAsync();
                _connection.Dispose();
            }
        }
        catch { /* ignore on shutdown */ }
        finally
        {
            _lock.Dispose();
        }
    }
}
