using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Library.Api.Hubs;
using Library.Contracts.DTOs;
using Library.Contracts.Events;
using Library.Contracts.Messaging;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Library.Api.Services;

public sealed class RealtimeNotificationSubscriber : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IRabbitMqConnectionProvider _connectionProvider;
    private readonly IHubContext<ReservationHub> _hubContext;
    private readonly ILogger<RealtimeNotificationSubscriber> _logger;
    private IChannel? _channel;

    public RealtimeNotificationSubscriber(
        IRabbitMqConnectionProvider connectionProvider,
        IHubContext<ReservationHub> hubContext,
        ILogger<RealtimeNotificationSubscriber> logger)
    {
        _connectionProvider = connectionProvider;
        _hubContext = hubContext;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("RealtimeNotificationSubscriber starting...");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var connection = await _connectionProvider.GetConnectionAsync(stoppingToken);
                _channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

                await _channel.ExchangeDeclareAsync(
                    exchange: RabbitMqTopology.DomainEventsExchange,
                    type: ExchangeType.Topic,
                    durable: true,
                    autoDelete: false,
                    cancellationToken: stoppingToken);

                await _channel.QueueDeclareAsync(
                    queue: RabbitMqTopology.RealtimeQueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    cancellationToken: stoppingToken);

                await _channel.QueueBindAsync(
                    queue: RabbitMqTopology.RealtimeQueueName,
                    exchange: RabbitMqTopology.DomainEventsExchange,
                    routingKey: RabbitMqTopology.ReservationWildcardRoutingKey,
                    cancellationToken: stoppingToken);

                await _channel.BasicQosAsync(0, 10, false, stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(_channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    try
                    {
                        var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                        var domainEvent = JsonSerializer.Deserialize<ReservationDomainEvent>(json, JsonOptions);

                        if (domainEvent is not null)
                        {
                            var notification = new ReservationStatusChangedNotification(
                                EventId: domainEvent.EventId,
                                ReservationId: domainEvent.ReservationId,
                                BookId: domainEvent.BookId,
                                BookTitle: domainEvent.BookTitle,
                                UserId: domainEvent.UserId,
                                UserName: domainEvent.UserName,
                                Status: domainEvent.Status,
                                RejectReason: domainEvent.RejectReason,
                                AvailableCopies: domainEvent.AvailableCopies,
                                CorrelationId: domainEvent.CorrelationId,
                                OccurredAtUtc: domainEvent.OccurredAtUtc);

                            await _hubContext.Clients.All.SendAsync(
                                "ReservationStatusChanged",
                                notification,
                                stoppingToken);

                            _logger.LogInformation(
                                "Pushed SignalR ReservationStatusChanged for Reservation {ReservationId} -> {Status} [CorrelationId: {CorrelationId}]",
                                notification.ReservationId, notification.Status, notification.CorrelationId);
                        }

                        await _channel.BasicAckAsync(ea.DeliveryTag, false);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error broadcasting SignalR notification.");
                        await _channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false);
                    }
                };

                await _channel.BasicConsumeAsync(
                    queue: RabbitMqTopology.RealtimeQueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                _logger.LogInformation("RealtimeNotificationSubscriber listening on '{Queue}'.", RabbitMqTopology.RealtimeQueueName);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "RealtimeNotificationSubscriber lost connection. Reconnecting in 3s...");
                try { await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken); }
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
        }
        catch { /* ignore on shutdown */ }

        await base.StopAsync(cancellationToken);
    }
}
