using System.Text;
using System.Text.Json;
using Library.Contracts.Events;
using Library.Contracts.Messaging;
using Library.Contracts.Serialization;
using Library.Data;
using Library.Data.Entities;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Library.Worker;

public sealed class AuditEventSubscriber : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = LibraryJsonOptions.Default;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<AuditEventSubscriber> _logger;
    private IConnection? _connection;
    private IChannel? _channel;

    public AuditEventSubscriber(
        IServiceScopeFactory scopeFactory,
        IConfiguration config,
        ILogger<AuditEventSubscriber> logger)
    {
        _scopeFactory = scopeFactory;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AuditEventSubscriber starting...");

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

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_channel is not null) { try { _channel.Dispose(); } catch { } _channel = null; }
                if (_connection is not null) { try { _connection.Dispose(); } catch { } _connection = null; }

                _connection = await factory.CreateConnectionAsync(stoppingToken);
                _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

                await _channel.ExchangeDeclareAsync(
                    exchange: RabbitMqTopology.DomainEventsExchange,
                    type: ExchangeType.Topic,
                    durable: true,
                    autoDelete: false,
                    cancellationToken: stoppingToken);

                await _channel.QueueDeclareAsync(
                    queue: RabbitMqTopology.AuditQueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    cancellationToken: stoppingToken);

                await _channel.QueueBindAsync(
                    queue: RabbitMqTopology.AuditQueueName,
                    exchange: RabbitMqTopology.DomainEventsExchange,
                    routingKey: RabbitMqTopology.ReservationWildcardRoutingKey,
                    cancellationToken: stoppingToken);

                await _channel.BasicQosAsync(0, 5, false, stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(_channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    try
                    {
                        var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                        var evt = JsonSerializer.Deserialize<ReservationDomainEvent>(json, JsonOptions);
                        if (evt is not null)
                        {
                            using var scope = _scopeFactory.CreateScope();
                            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

                            var exists = await db.AuditLogs.AsNoTracking().AnyAsync(a => a.EventId == evt.EventId, stoppingToken);
                            if (!exists)
                            {
                                db.AuditLogs.Add(new AuditLog
                                {
                                    Id = Guid.NewGuid(),
                                    EventId = evt.EventId,
                                    EventType = evt.EventType,
                                    RoutingKey = evt.RoutingKey,
                                    ReservationId = evt.ReservationId,
                                    BookId = evt.BookId,
                                    UserId = evt.UserId,
                                    Actor = evt.Actor,
                                    Summary = evt.Summary,
                                    PayloadJson = json,
                                    CorrelationId = evt.CorrelationId,
                                    OccurredAtUtc = evt.OccurredAtUtc
                                });
                                await db.SaveChangesAsync(stoppingToken);

                                _logger.LogInformation(
                                    "[CorrelationId: {CorrelationId}] AuditEventSubscriber recorded {EventType} for Reservation {ReservationId}",
                                    evt.CorrelationId, evt.EventType, evt.ReservationId);
                            }
                        }

                        await _channel.BasicAckAsync(ea.DeliveryTag, false);
                    }
                    catch (JsonException jex)
                    {
                        _logger.LogWarning(jex, "AuditEventSubscriber received malformed JSON. Discarding.");
                        await _channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "AuditEventSubscriber failed to persist event (transient). Requeuing.");
                        try { await _channel.BasicNackAsync(ea.DeliveryTag, false, requeue: true); } catch { }
                    }
                };

                await _channel.BasicConsumeAsync(
                    queue: RabbitMqTopology.AuditQueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                _logger.LogInformation("AuditEventSubscriber listening on '{Queue}'.", RabbitMqTopology.AuditQueueName);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "AuditEventSubscriber lost RabbitMQ connection. Retrying in 3s...");
                try { await Task.Delay(3000, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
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
        catch { /* ignore */ }

        await base.StopAsync(cancellationToken);
    }
}
