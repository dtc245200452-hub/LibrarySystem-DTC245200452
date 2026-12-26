using System.Text;
using System.Text.Json;
using Library.Contracts.Events;
using Library.Contracts.Messaging;
using Library.Contracts.Serialization;
using RabbitMQ.Client;

namespace Library.Api.Services;

public sealed class RabbitMqPublisher : IRabbitMqPublisher, IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = LibraryJsonOptions.Default;

    private readonly IRabbitMqConnectionProvider _connectionProvider;
    private readonly IConfiguration _config;
    private readonly ILogger<RabbitMqPublisher> _logger;
    private readonly SemaphoreSlim _publishLock = new(1, 1);
    private IChannel? _channel;
    private bool _topologyDeclared;

    public RabbitMqPublisher(
        IRabbitMqConnectionProvider connectionProvider,
        IConfiguration config,
        ILogger<RabbitMqPublisher> logger)
    {
        _connectionProvider = connectionProvider;
        _config = config;
        _logger = logger;
    }

    private async Task EnsureChannelAndTopologyAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true } && _topologyDeclared)
        {
            return;
        }

        if (_channel is not null)
        {
            try { _channel.Dispose(); } catch { /* ignore stale channel */ }
            _channel = null;
        }

        var connection = await _connectionProvider.GetConnectionAsync(ct);
        _channel = await connection.CreateChannelAsync(cancellationToken: ct);

        var workQueue = _config["RabbitMQ:QueueName"] ?? RabbitMqTopology.DefaultWorkQueue;
        var dlqQueue = RabbitMqTopology.GetDeadLetterQueue(workQueue);

        // 1. Dead-Letter Exchange & Queue
        await _channel.ExchangeDeclareAsync(
            exchange: RabbitMqTopology.DeadLetterExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: ct);

        await _channel.QueueDeclareAsync(
            queue: dlqQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: ct);

        await _channel.QueueBindAsync(
            queue: dlqQueue,
            exchange: RabbitMqTopology.DeadLetterExchange,
            routingKey: dlqQueue,
            cancellationToken: ct);

        // 2. Main Work Queue (hỗ trợ mức ưu tiên Priority 1-3)
        var queueArgs = RabbitMqTopology.CreateWorkQueueArguments(workQueue);

        await _channel.QueueDeclareAsync(
            queue: workQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: queueArgs,
            cancellationToken: ct);

        // 3. Domain Events Topic Exchange & Subscriber Queues
        await _channel.ExchangeDeclareAsync(
            exchange: RabbitMqTopology.DomainEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: ct);

        await _channel.QueueDeclareAsync(
            queue: RabbitMqTopology.AuditQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: ct);

        await _channel.QueueBindAsync(
            queue: RabbitMqTopology.AuditQueueName,
            exchange: RabbitMqTopology.DomainEventsExchange,
            routingKey: RabbitMqTopology.ReservationWildcardRoutingKey,
            cancellationToken: ct);

        await _channel.QueueDeclareAsync(
            queue: RabbitMqTopology.RealtimeQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: ct);

        await _channel.QueueBindAsync(
            queue: RabbitMqTopology.RealtimeQueueName,
            exchange: RabbitMqTopology.DomainEventsExchange,
            routingKey: RabbitMqTopology.ReservationWildcardRoutingKey,
            cancellationToken: ct);

        _topologyDeclared = true;
        _logger.LogInformation(
            "RabbitMQ topology initialized: WorkQueue={WorkQueue}, DLQ={Dlq}, TopicExchange={Exchange}",
            workQueue, dlqQueue, RabbitMqTopology.DomainEventsExchange);
    }

    public async Task PublishRawToQueueAsync(
        string queueName,
        string payloadJson,
        string? correlationId,
        string? messageId = null,
        byte priority = 1,
        CancellationToken ct = default)
    {
        await _publishLock.WaitAsync(ct);
        try
        {
            await EnsureChannelAndTopologyAsync(ct);

            var clampedPriority = Math.Clamp(priority, (byte)1, RabbitMqTopology.MaxPriority);
            var body = Encoding.UTF8.GetBytes(payloadJson);
            var props = new BasicProperties
            {
                Persistent = true,
                Priority = clampedPriority,
                ContentType = "application/json",
                CorrelationId = correlationId,
                MessageId = messageId ?? Guid.NewGuid().ToString("N"),
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            };

            await _channel!.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: queueName,
                mandatory: true,
                basicProperties: props,
                body: body,
                cancellationToken: ct);

            _logger.LogInformation(
                "Published message {MessageId} (Priority={Priority}) to queue '{Queue}' [CorrelationId: {CorrelationId}]",
                props.MessageId, clampedPriority, queueName, correlationId);
        }
        catch
        {
            _topologyDeclared = false;
            throw;
        }
        finally
        {
            _publishLock.Release();
        }
    }

    public async Task PublishDomainEventAsync(ReservationDomainEvent domainEvent, CancellationToken ct = default)
    {
        await _publishLock.WaitAsync(ct);
        try
        {
            await EnsureChannelAndTopologyAsync(ct);

            var json = JsonSerializer.Serialize(domainEvent, JsonOptions);
            var body = Encoding.UTF8.GetBytes(json);
            var props = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json",
                CorrelationId = domainEvent.CorrelationId,
                MessageId = domainEvent.EventId.ToString("N"),
                Type = domainEvent.EventType,
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            };

            await _channel!.BasicPublishAsync(
                exchange: RabbitMqTopology.DomainEventsExchange,
                routingKey: domainEvent.RoutingKey,
                mandatory: false,
                basicProperties: props,
                body: body,
                cancellationToken: ct);

            _logger.LogInformation(
                "Published domain event {EventType} ({RoutingKey}) for Reservation {ReservationId} [CorrelationId: {CorrelationId}]",
                domainEvent.EventType, domainEvent.RoutingKey, domainEvent.ReservationId, domainEvent.CorrelationId);
        }
        catch (Exception ex)
        {
            _topologyDeclared = false;
            _logger.LogWarning(
                ex,
                "Failed to publish domain event {EventType} for Reservation {ReservationId}",
                domainEvent.EventType, domainEvent.ReservationId);
            throw;
        }
        finally
        {
            _publishLock.Release();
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
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error disposing RabbitMQ publisher channel.");
        }
        finally
        {
            _publishLock.Dispose();
        }
    }
}
