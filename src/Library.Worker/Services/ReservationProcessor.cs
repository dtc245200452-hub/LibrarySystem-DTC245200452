using Library.Contracts.Enums;
using Library.Contracts.Events;
using Library.Data;
using Library.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Library.Worker.Services;

public interface IReservationProcessor
{
    Task<ReservationDomainEvent?> ProcessAsync(ReservationCreatedEvent evt, CancellationToken ct = default);
}

public sealed class ReservationProcessor : IReservationProcessor
{
    public const string ConsumerName = "ReservationConsumer";
    public const int MaxActiveBooksPerUser = 5;

    private readonly LibraryDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<ReservationProcessor> _logger;

    public ReservationProcessor(
        LibraryDbContext db,
        IConfiguration config,
        ILogger<ReservationProcessor> logger)
    {
        _db = db;
        _config = config;
        _logger = logger;
    }

    public async Task<ReservationDomainEvent?> ProcessAsync(ReservationCreatedEvent evt, CancellationToken ct = default)
    {
        var correlationId = evt.CorrelationId ?? "N/A";
        var holdDurationSeconds = _config.GetValue<int?>("Reservation:HoldDurationSeconds") ?? 1800;
        var maxActivePerUser = _config.GetValue<int?>("Reservation:MaxActiveBooksPerUser") ?? MaxActiveBooksPerUser;
        var now = DateTime.UtcNow;

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        // 1. Idempotency check qua bảng ProcessedMessages (Vá BUG-05 & MR-02)
        var alreadyProcessed = await _db.ProcessedMessages
            .AsNoTracking()
            .AnyAsync(p => p.MessageId == evt.MessageId && p.ConsumerName == ConsumerName, ct);

        if (alreadyProcessed)
        {
            _logger.LogInformation(
                "[CorrelationId: {CorrelationId}] Message {MessageId} already processed. Idempotency applied.",
                correlationId, evt.MessageId);
            await tx.RollbackAsync(ct);
            return null;
        }

        var reservation = await _db.Reservations
            .Include(r => r.Book)
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == evt.ReservationId, ct);

        if (reservation is null)
        {
            _logger.LogWarning(
                "[CorrelationId: {CorrelationId}] Reservation {ReservationId} not found in DB.",
                correlationId, evt.ReservationId);
            await tx.RollbackAsync(ct);
            return null;
        }

        if (reservation.Status != ReservationStatus.Pending)
        {
            _logger.LogInformation(
                "[CorrelationId: {CorrelationId}] Reservation {ReservationId} already in status {Status}. Skipping.",
                correlationId, evt.ReservationId, reservation.Status);
            _db.ProcessedMessages.Add(new ProcessedMessage
            {
                MessageId = evt.MessageId,
                ConsumerName = ConsumerName,
                ReservationId = evt.ReservationId,
                CorrelationId = correlationId,
                ProcessedAtUtc = now
            });
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return null;
        }

        // 2. Quy tắc nghiệp vụ ADR-03: Chặn đặt trùng đầu sách đang giữ/mượn
        var hasDuplicateBook = await _db.Reservations
            .AsNoTracking()
            .AnyAsync(r =>
                r.Id != reservation.Id &&
                r.UserId == reservation.UserId &&
                r.BookId == reservation.BookId &&
                (r.Status == ReservationStatus.Reserved || r.Status == ReservationStatus.Borrowed), ct);

        if (hasDuplicateBook)
        {
            reservation.Status = ReservationStatus.Rejected;
            reservation.RejectReason = "Độc giả đang giữ chỗ hoặc đang mượn cuốn sách này.";
            reservation.ProcessedAt = now;
        }
        else
        {
            // 3. Quy tắc nghiệp vụ ADR-03: Giới hạn tối đa 5 cuốn đang giữ/mượn trên mỗi độc giả
            var activeCount = await _db.Reservations
                .AsNoTracking()
                .CountAsync(r =>
                    r.Id != reservation.Id &&
                    r.UserId == reservation.UserId &&
                    (r.Status == ReservationStatus.Reserved || r.Status == ReservationStatus.Borrowed), ct);

            if (activeCount >= maxActivePerUser)
            {
                reservation.Status = ReservationStatus.Rejected;
                reservation.RejectReason = $"Độc giả đã đạt giới hạn tối đa {maxActivePerUser} cuốn sách đang giữ hoặc đang mượn.";
                reservation.ProcessedAt = now;
            }
            else
            {
                // 4. Chống Race Condition / Overbooking bằng Atomic SQL Update TRONG CÙNG DB TRANSACTION
                var rowsAffected = await _db.Database.ExecuteSqlInterpolatedAsync(
                    $@"UPDATE ""Books""
                       SET ""AvailableCopies"" = ""AvailableCopies"" - 1, ""UpdatedAt"" = {now}
                       WHERE ""Id"" = {evt.BookId} AND ""AvailableCopies"" > 0",
                    ct);

                if (rowsAffected > 0)
                {
                    reservation.Status = ReservationStatus.Reserved;
                    reservation.ProcessedAt = now;
                    reservation.ExpiresAt = now.AddSeconds(holdDurationSeconds);

                    _logger.LogInformation(
                        "[CorrelationId: {CorrelationId}] SUCCESS: Book {BookId} reserved for Reservation {ReservationId} until {ExpiresAt:O}.",
                        correlationId, evt.BookId, evt.ReservationId, reservation.ExpiresAt);
                }
                else
                {
                    reservation.Status = ReservationStatus.Rejected;
                    reservation.RejectReason = "Sách đã hết bản khả dụng tại thời điểm xử lý.";
                    reservation.ProcessedAt = now;

                    _logger.LogInformation(
                        "[CorrelationId: {CorrelationId}] REJECTED: Book {BookId} has no available copies for Reservation {ReservationId}.",
                        correlationId, evt.BookId, evt.ReservationId);
                }
            }
        }

        // 5. Ghi nhận Idempotency key trong cùng Transaction
        _db.ProcessedMessages.Add(new ProcessedMessage
        {
            MessageId = evt.MessageId,
            ConsumerName = ConsumerName,
            ReservationId = reservation.Id,
            CorrelationId = correlationId,
            ProcessedAtUtc = now
        });

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var availableAfter = await _db.Books
            .AsNoTracking()
            .Where(b => b.Id == reservation.BookId)
            .Select(b => (int?)b.AvailableCopies)
            .FirstOrDefaultAsync(ct);

        var isReserved = reservation.Status == ReservationStatus.Reserved;
        return new ReservationDomainEvent(
            EventId: Guid.NewGuid(),
            EventType: isReserved ? "ReservationReserved" : "ReservationRejected",
            RoutingKey: isReserved ? "reservation.reserved" : "reservation.rejected",
            ReservationId: reservation.Id,
            BookId: reservation.BookId,
            BookTitle: reservation.Book?.Title,
            UserId: reservation.UserId,
            UserName: reservation.User?.FullName,
            Status: reservation.Status,
            RejectReason: reservation.RejectReason,
            AvailableCopies: availableAfter,
            Actor: "ReservationWorker",
            Summary: isReserved
                ? $"Worker xác nhận giữ sách '{reservation.Book?.Title}' cho {reservation.User?.FullName}."
                : $"Worker từ chối đặt sách '{reservation.Book?.Title}': {reservation.RejectReason}",
            CorrelationId: correlationId,
            OccurredAtUtc: now,
            Priority: reservation.Priority);
    }
}
