using Library.Contracts.Enums;

namespace Library.Contracts.DTOs;

public record AuditLogDto(
    Guid Id,
    Guid EventId,
    string EventType,
    string RoutingKey,
    Guid? ReservationId,
    Guid? BookId,
    Guid? UserId,
    string Actor,
    string Summary,
    string? CorrelationId,
    DateTime OccurredAtUtc
);

public record LibraryStatsDto(
    int TotalBooks,
    int TotalCopies,
    int AvailableCopies,
    int TotalUsers,
    int PendingReservations,
    int ReservedReservations,
    int BorrowedReservations,
    int ReturnedReservations,
    int RejectedReservations,
    int CancelledReservations,
    int ExpiredReservations,
    int PendingOutboxMessages,
    int TotalAuditLogs,
    DateTime GeneratedAtUtc
);

public record ReservationStatusChangedNotification(
    Guid EventId,
    Guid ReservationId,
    Guid BookId,
    string? BookTitle,
    Guid UserId,
    string? UserName,
    ReservationStatus Status,
    string? RejectReason,
    int? AvailableCopies,
    string? CorrelationId,
    DateTime OccurredAtUtc,
    int Priority = 1
);

public record BookInventoryChangedNotification(
    Guid EventId,
    Guid BookId,
    string? BookTitle,
    int AvailableCopies,
    string? CorrelationId,
    DateTime OccurredAtUtc
);
