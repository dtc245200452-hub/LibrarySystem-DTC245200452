using System.Text;
using System.Text.Json;
using Library.Contracts.Events;
using Library.Contracts.Messaging;
using Library.Contracts.Serialization;
using Library.Worker.Services;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Library.Worker;

public sealed class ReservationConsumer : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = LibraryJsonOptions.Default;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly WorkerEventPublisher _eventPublisher;
    private readonly IConfiguration _config;
    private readonly ILogger<ReservationConsumer> _logger;
    private IConnection? _connection;
    private IChannel? _channel;

    public ReservationConsumer(
        IServiceScopeFactory scopeFactory,
        WorkerEventPublisher eventPublisher,
        IConfiguration config,
        ILogger<ReservationConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _eventPublisher = eventPublisher;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ReservationConsumer BackgroundService is starting...");

        var host = _config["RabbitMQ:HostName"] ?? "localhost";
        var port = int.TryParse(_config["RabbitMQ:Port"], out var p) ? p : 5672;
        var user = _config["RabbitMQ:UserName"] ?? "guest";
        var pass = _config["RabbitMQ:Password"] ?? "guest";
        var queueName = _config["RabbitMQ:QueueName"] ?? RabbitMqTopology.DefaultWorkQueue;
        var dlqQueue = RabbitMqTopology.GetDeadLetterQueue(queueName);
        var maxRetryCount = _config.GetValue<int?>("RabbitMQ:MaxRetryCount") ?? 3;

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

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_channel is not null) { try { _channel.Dispose(); } catch { } _channel = null; }
                if (_connection is not null) { try { _connection.Dispose(); } catch { } _connection = null; }

                _logger.LogInformation("Connecting to RabbitMQ at {Host}:{Port}...", host, port);
                _connection = await factory.CreateConnectionAsync(stoppingToken);
                _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);
                _logger.LogInformation("ReservationConsumer connected to RabbitMQ.");

                await _channel.ExchangeDeclareAsync(
                    exchange: RabbitMqTopology.DeadLetterExchange,
                    type: ExchangeType.Direct,
                    durable: true,
                    autoDelete: false,
                    cancellationToken: stoppingToken);

                await _channel.QueueDeclareAsync(
                    queue: dlqQueue,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    cancellationToken: stoppingToken);

                await _channel.QueueBindAsync(
                    queue: dlqQueue,
                    exchange: RabbitMqTopology.DeadLetterExchange,
                    routingKey: dlqQueue,
                    cancellationToken: stoppingToken);

                var queueArgs = RabbitMqTopology.CreateWorkQueueArguments(queueName);

                await _channel.QueueDeclareAsync(
                    queue: queueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: queueArgs,
                    cancellationToken: stoppingToken);

                await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);
                _logger.LogInformation("Listening on queue '{Queue}' (DLQ: '{Dlq}', MaxRetry: {MaxRetry})...", queueName, dlqQueue, maxRetryCount);
                break;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("RabbitMQ setup/connect failed ({Message}). Retrying in 3s...", ex.Message);
                await Task.Delay(3000, stoppingToken);
            }
        }

        if (stoppingToken.IsCancellationRequested || _channel is null)
        {
            return;
        }

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var bodyBytes = ea.Body.ToArray();
            var json = Encoding.UTF8.GetString(bodyBytes);
            var correlationId = ea.BasicProperties?.CorrelationId ?? "N/A";
            var retryCount = ExtractRetryCount(ea.BasicProperties?.Headers);
            var msgPriority = ea.BasicProperties?.Priority ?? 1;

            using (_logger.BeginScope(new Dictionary<string, object>
            {
                ["ServiceName"] = "Library.Worker",
                ["CorrelationId"] = correlationId,
                ["DeliveryTag"] = ea.DeliveryTag,
                ["RetryCount"] = retryCount,
                ["Priority"] = msgPriority
            }))
            {
                _logger.LogInformation("[CorrelationId: {CorrelationId}] Received message (Priority={Priority}, Retry={RetryCount})", correlationId, msgPriority, retryCount);

                ReservationCreatedEvent? evt;
                try
                {
                    evt = JsonSerializer.Deserialize<ReservationCreatedEvent>(json, JsonOptions);
                }
                catch (JsonException jex)
                {
                    _logger.LogWarning(jex, "[CorrelationId: {CorrelationId}] Poison message (invalid JSON). Routing directly to DLQ.", correlationId);
                    await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                    return;
                }

                if (evt is null || evt.ReservationId == Guid.Empty || evt.BookId == Guid.Empty || evt.UserId == Guid.Empty)
                {
                    _logger.LogWarning("[CorrelationId: {CorrelationId}] Poison message (missing required IDs). Routing directly to DLQ.", correlationId);
                    await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                    return;
                }

                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var processor = scope.ServiceProvider.GetRequiredService<IReservationProcessor>();
                    var domainEvent = await processor.ProcessAsync(evt, stoppingToken);

                    if (domainEvent is not null)
                    {
                        await _eventPublisher.PublishDomainEventAsync(domainEvent, stoppingToken);
                    }

                    await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
                    _logger.LogInformation("[CorrelationId: {CorrelationId}] Message ACKed for Reservation {ReservationId}.", correlationId, evt.ReservationId);
                }
                catch (Exception ex)
                {
                    if (retryCount < maxRetryCount)
                    {
                        var nextRetry = retryCount + 1;
                        var delaySeconds = (int)Math.Pow(2, retryCount); // 1s, 2s, 4s
                        _logger.LogWarning(
                            ex,
                            "[CorrelationId: {CorrelationId}] Transient error processing Reservation {ReservationId}. Retrying ({NextRetry}/{MaxRetry}) after {Delay}s...",
                            correlationId, evt.ReservationId, nextRetry, maxRetryCount, delaySeconds);

                        try
                        {
                            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
                            var retryHeaders = new Dictionary<string, object?>
                            {
                                [RabbitMqTopology.RetryCountHeader] = nextRetry,
                                [RabbitMqTopology.LastErrorHeader] = ex.Message
                            };
                            var props = new BasicProperties
                            {
                                Persistent = true,
                                Priority = (byte)Math.Clamp(evt.Priority, 1, RabbitMqTopology.MaxPriority),
                                ContentType = "application/json",
                                CorrelationId = correlationId,
                                MessageId = ea.BasicProperties?.MessageId ?? evt.MessageId.ToString("N"),
                                Headers = retryHeaders
                            };

                            await _channel.BasicPublishAsync(
                                exchange: string.Empty,
                                routingKey: queueName,
                                mandatory: true,
                                basicProperties: props,
                                body: bodyBytes,
                                cancellationToken: stoppingToken);

                            await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
                        }
                        catch (Exception pubEx)
                        {
                            _logger.LogError(pubEx, "Failed to republish retry message; requeuing to avoid premature DLQ.");
                            try { await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true); } catch { }
                        }
                    }
                    else
                    {
                        _logger.LogError(
                            ex,
                            "[CorrelationId: {CorrelationId}] Exhausted {MaxRetry} retries for Reservation {ReservationId}. Routing to DLQ.",
                            correlationId, maxRetryCount, evt.ReservationId);

                        await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                    }
                }
            }
        };

        await _channel.BasicConsumeAsync(
            queue: queueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private static int ExtractRetryCount(IDictionary<string, object?>? headers)
    {
        if (headers is null || !headers.TryGetValue(RabbitMqTopology.RetryCountHeader, out var raw) || raw is null)
        {
            return 0;
        }

        return raw switch
        {
            int i => i,
            long l => (int)l,
            byte b => b,
            byte[] bytes when int.TryParse(Encoding.UTF8.GetString(bytes), out var parsed) => parsed,
            _ when int.TryParse(raw.ToString(), out var parsed) => parsed,
            _ => 0
        };
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Stopping ReservationConsumer...");
        try
        {
            if (_channel is not null)
            {
                await _channel.CloseAsync(cancellationToken);
                _channel.Dispose();
            }
            if (_connection is not null)
            {
                await _connection.CloseAsync(cancellationToken);
                _connection.Dispose();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error closing RabbitMQ channel/connection on worker stop.");
        }

        await base.StopAsync(cancellationToken);
    }
}
