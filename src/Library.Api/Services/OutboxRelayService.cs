using System.Text.Json;
using Library.Contracts.Events;
using Library.Contracts.Messaging;
using Library.Contracts.Serialization;
using Library.Data;
using Microsoft.EntityFrameworkCore;

namespace Library.Api.Services;

public sealed class OutboxRelayService : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = LibraryJsonOptions.Default;

    private const int MaxOutboxRetries = 10;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IRabbitMqPublisher _publisher;
    private readonly OutboxSignal _signal;
    private readonly ILogger<OutboxRelayService> _logger;

    public OutboxRelayService(
        IServiceScopeFactory scopeFactory,
        IRabbitMqPublisher publisher,
        OutboxSignal signal,
        ILogger<OutboxRelayService> logger)
    {
        _scopeFactory = scopeFactory;
        _publisher = publisher;
        _signal = signal;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OutboxRelayService started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var processedAny = await ProcessPendingBatchAsync(stoppingToken);
                if (!processedAny)
                {
                    await _signal.WaitAsync(TimeSpan.FromSeconds(1), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "OutboxRelayService encountered an error. Retrying in 2s...");
                try { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("OutboxRelayService stopped.");
    }

    private async Task<bool> ProcessPendingBatchAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

        var batch = await db.OutboxMessages
            .Where(m => m.ProcessedAtUtc == null && m.RetryCount < MaxOutboxRetries)
            .OrderByDescending(m => m.Priority)
            .ThenBy(m => m.CreatedAtUtc)
            .Take(20)
            .ToListAsync(ct);

        if (batch.Count == 0)
        {
            return false;
        }

        var anySucceeded = false;

        foreach (var msg in batch)
        {
            try
            {
                if (string.Equals(msg.Destination, RabbitMqTopology.DomainEventsExchange, StringComparison.Ordinal))
                {
                    var domainEvt = JsonSerializer.Deserialize<ReservationDomainEvent>(msg.Payload, JsonOptions);
                    if (domainEvt is not null)
                    {
                        await _publisher.PublishDomainEventAsync(domainEvt, ct);
                    }
                }
                else
                {
                    await _publisher.PublishRawToQueueAsync(
                        queueName: msg.Destination,
                        payloadJson: msg.Payload,
                        correlationId: msg.CorrelationId,
                        messageId: msg.Id.ToString("N"),
                        priority: msg.Priority,
                        ct: ct);
                }

                msg.ProcessedAtUtc = DateTime.UtcNow;
                msg.LastError = null;
                anySucceeded = true;
            }
            catch (Exception ex)
            {
                msg.RetryCount++;
                msg.LastError = ex.Message.Length > 950 ? ex.Message[..950] : ex.Message;
                _logger.LogWarning(
                    "Outbox message {OutboxId} deferred (RetryCount={RetryCount}) [CorrelationId: {CorrelationId}]: {Error}",
                    msg.Id, msg.RetryCount, msg.CorrelationId, ex.Message);

                // Stop batch immediately when broker is unreachable to preserve ordering
                await db.SaveChangesAsync(ct);
                return false;
            }
        }

        await db.SaveChangesAsync(ct);
        return anySucceeded;
    }
}
