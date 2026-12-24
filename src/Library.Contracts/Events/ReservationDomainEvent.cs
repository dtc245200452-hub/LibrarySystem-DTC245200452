using Library.Contracts.Enums;

namespace Library.Contracts.Events;

public record ReservationDomainEvent(
    Guid EventId,
    string EventType,
    string RoutingKey,
    Guid ReservationId,
    Guid BookId,
    string? BookTitle,
    Guid UserId,
    string? UserName,
    ReservationStatus Status,
    string? RejectReason,
    int? AvailableCopies,
    string Actor,
    string Summary,
    string? CorrelationId,
    DateTime OccurredAtUtc,
    int Priority = 1
);
