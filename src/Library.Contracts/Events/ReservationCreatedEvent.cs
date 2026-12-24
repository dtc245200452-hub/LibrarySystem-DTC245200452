namespace Library.Contracts.Events;

public record ReservationCreatedEvent(
    Guid MessageId,
    Guid ReservationId,
    Guid BookId,
    Guid UserId,
    string? CorrelationId = null,
    DateTime CreatedAtUtc = default,
    int Priority = 1
);
