using Library.Contracts.Enums;

namespace Library.Contracts.DTOs;

public record CreateReservationRequest(
    Guid BookId,
    Guid UserId
);

public record ReservationDto(
    Guid Id,
    Guid BookId,
    string? BookTitle,
    Guid UserId,
    string? UserName,
    string? StudentCode,
    ReservationStatus Status,
    string? RejectReason,
    string? CorrelationId,
    DateTime CreatedAt,
    DateTime? ProcessedAt,
    DateTime? ExpiresAt,
    DateTime? BorrowedAt,
    DateTime? ReturnedAt,
    DateTime? CancelledAt
);

public record ReservationStatusResponse(
    Guid Id,
    ReservationStatus Status,
    string? Message = null,
    string? CorrelationId = null
);
