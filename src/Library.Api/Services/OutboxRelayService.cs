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
        var consecutiveFailures = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = await ProcessPendingBatchInternalAsync(stoppingToken);
                if (result == BatchOutcome.Processed)
                {
                    consecutiveFailures = 0;
                    continue;
                }

                if (result == BatchOutcome.BrokerUnavailable)
                {
                    consecutiveFailures++;
                    var backoffSeconds = Math.Min(15, (int)Math.Pow(2, Math.Min(consecutiveFailures, 4)));
                    await _signal.WaitAsync(TimeSpan.FromSeconds(backoffSeconds), stoppingToken);
                    continue;
                }

                consecutiveFailures = 0;
                await _signal.WaitAsync(TimeSpan.FromSeconds(1), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                consecutiveFailures++;
                _logger.LogWarning(ex, "OutboxRelayService encountered an error. Retrying in 2s...");
                try { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("OutboxRelayService stopped.");
    }

    public Task<bool> ProcessPendingBatchAsync(CancellationToken ct = default)
        => ProcessPendingBatchInternalAsync(ct).ContinueWith(t => t.Result == BatchOutcome.Processed, ct, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

    private enum BatchOutcome { Empty, Processed, BrokerUnavailable }

    private async Task<BatchOutcome> ProcessPendingBatchInternalAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

        var batch = await db.OutboxMessages
            .Where(m => m.ProcessedAtUtc == null)
            .OrderByDescending(m => m.Priority)
            .ThenBy(m => m.CreatedAtUtc)
            .Take(20)
            .ToListAsync(ct);

        if (batch.Count == 0)
        {
            return BatchOutcome.Empty;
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
            catch (JsonException jex)
            {
                // Poison payload: đánh dấu hoàn tất kèm lỗi để không chặn Head-of-Line các đơn phía sau
                msg.RetryCount++;
                msg.ProcessedAtUtc = DateTime.UtcNow;
                msg.LastError = $"PoisonPayload: {(jex.Message.Length > 900 ? jex.Message[..900] : jex.Message)}";
                _logger.LogError(jex, "Outbox poison payload {OutboxId} skipped permanently.", msg.Id);
            }
            catch (Exception ex)
            {
                msg.RetryCount++;
                msg.LastError = ex.Message.Length > 950 ? ex.Message[..950] : ex.Message;
                _logger.LogWarning(
                    "Outbox message {OutboxId} deferred (RetryCount={RetryCount}) [CorrelationId: {CorrelationId}]: {Error}",
                    msg.Id, msg.RetryCount, msg.CorrelationId, ex.Message);

                // Dừng batch ngay khi Broker chưa kết nối được để giữ thứ tự & đợi backoff (không bao giờ bỏ rơi đơn hàng)
                await db.SaveChangesAsync(ct);
                return BatchOutcome.BrokerUnavailable;
            }
        }

        await db.SaveChangesAsync(ct);
        return anySucceeded ? BatchOutcome.Processed : BatchOutcome.Empty;
    }
}
