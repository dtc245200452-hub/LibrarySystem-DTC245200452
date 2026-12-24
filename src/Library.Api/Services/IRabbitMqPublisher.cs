using Library.Contracts.Events;

namespace Library.Api.Services;

public interface IRabbitMqPublisher
{
    Task PublishRawToQueueAsync(string queueName, string payloadJson, string? correlationId, string? messageId = null, byte priority = 1, CancellationToken ct = default);
    Task PublishDomainEventAsync(ReservationDomainEvent domainEvent, CancellationToken ct = default);
}
