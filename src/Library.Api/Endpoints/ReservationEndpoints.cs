using System.Text.Json;
using Library.Api.Auth;
using Library.Api.Middleware;
using Library.Api.Services;
using Library.Contracts.DTOs;
using Library.Contracts.Enums;
using Library.Contracts.Events;
using Library.Contracts.Messaging;
using Library.Contracts.Serialization;
using Library.Data;
using Library.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Library.Api.Endpoints;

public static class ReservationEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = LibraryJsonOptions.Default;

    public static RouteGroupBuilder MapReservationEndpoints(this RouteGroupBuilder group)
    {
        // GET /reservations - Danh sách tổng hợp đặt mượn (có lọc theo status, userId, priority, phân trang)
        group.MapGet("/", async (
            LibraryDbContext db,
            ReservationStatus? status,
            Guid? userId,
            int? priority,
            int page = 1,
            int pageSize = 50) =>
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 200);

            var query = db.Reservations
                .AsNoTracking()
                .Include(r => r.Book)
                .Include(r => r.User)
                .AsQueryable();

            if (status.HasValue)
            {
                query = query.Where(r => r.Status == status.Value);
            }

            if (userId.HasValue)
            {
                query = query.Where(r => r.UserId == userId.Value);
            }

            if (priority.HasValue)
            {
                query = query.Where(r => r.Priority == priority.Value);
            }

            var list = await query
                .OrderByDescending(r => r.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new ReservationDto(
                    r.Id,
                    r.BookId,
                    r.Book != null ? r.Book.Title : null,
                    r.UserId,
                    r.User != null ? r.User.FullName : null,
                    r.User != null ? r.User.StudentCode : null,
                    r.Status,
                    r.RejectReason,
                    r.CorrelationId,
                    r.CreatedAt,
                    r.ProcessedAt,
                    r.ExpiresAt,
                    r.BorrowedAt,
                    r.ReturnedAt,
                    r.CancelledAt,
                    r.Priority
                ))
                .ToListAsync();

            return Results.Ok(list);
        })
        .WithName("GetReservations")
        .WithSummary("Tra cứu danh sách tổng hợp yêu cầu đặt mượn")
        .Produces<List<ReservationDto>>(StatusCodes.Status200OK);

        // POST /reservations - Gửi yêu cầu đặt mượn sách (Transactional Outbox - Vá BUG-03)
        group.MapPost("/", async (
            CreateReservationRequest request,
            LibraryDbContext db,
            OutboxSignal outboxSignal,
            IConfiguration config,
            HttpContext httpContext,
            ILogger<Program> logger) =>
        {
            var correlationId = httpContext.Items[CorrelationIdMiddleware.HeaderKey]?.ToString() ?? Guid.NewGuid().ToString("N");
            logger.LogInformation(
                "[CorrelationId: {CorrelationId}] POST /reservations: User {UserId} requesting Book {BookId}",
                correlationId, request.UserId, request.BookId);

            if (request.BookId == Guid.Empty || request.UserId == Guid.Empty)
            {
                return Results.BadRequest(new { message = "BookId và UserId là bắt buộc.", correlationId });
            }

            var priority = request.Priority == 0 ? 1 : request.Priority;
            if (priority is < 1 or > RabbitMqTopology.MaxPriority)
            {
                return Results.BadRequest(new { message = "Priority chỉ nhận 1 (Thường), 2 (Cao) hoặc 3 (Khẩn).", correlationId });
            }

            var bookExists = await db.Books.AsNoTracking().AnyAsync(b => b.Id == request.BookId);
            if (!bookExists)
            {
                return Results.NotFound(new { message = $"Không tìm thấy sách với mã: {request.BookId}", correlationId });
            }

            var userExists = await db.Users.AsNoTracking().AnyAsync(u => u.Id == request.UserId);
            if (!userExists)
            {
                return Results.NotFound(new { message = $"Không tìm thấy người dùng với mã: {request.UserId}", correlationId });
            }

            var workQueue = config["RabbitMQ:QueueName"] ?? RabbitMqTopology.DefaultWorkQueue;
            var now = DateTime.UtcNow;
            var reservationId = Guid.NewGuid();
            var messageId = Guid.NewGuid();

            var reservation = new Reservation
            {
                Id = reservationId,
                BookId = request.BookId,
                UserId = request.UserId,
                Status = ReservationStatus.Pending,
                Priority = priority,
                CorrelationId = correlationId,
                CreatedAt = now
            };

            var evt = new ReservationCreatedEvent(
                MessageId: messageId,
                ReservationId: reservationId,
                BookId: request.BookId,
                UserId: request.UserId,
                CorrelationId: correlationId,
                CreatedAtUtc: now,
                Priority: priority);

            var outbox = new OutboxMessage
            {
                Id = messageId,
                EventType = nameof(ReservationCreatedEvent),
                Destination = workQueue,
                RoutingKey = workQueue,
                Payload = JsonSerializer.Serialize(evt, JsonOptions),
                Priority = (byte)priority,
                CorrelationId = correlationId,
                CreatedAtUtc = now
            };

            await using var tx = await db.Database.BeginTransactionAsync();
            db.Reservations.Add(reservation);
            db.OutboxMessages.Add(outbox);
            await db.SaveChangesAsync();
            await tx.CommitAsync();

            logger.LogInformation(
                "[CorrelationId: {CorrelationId}] Reservation {ReservationId} & OutboxMessage {OutboxId} committed atomically (Status=Pending)",
                correlationId, reservation.Id, outbox.Id);

            // Đánh thức OutboxRelayService đẩy ngay sang RabbitMQ
            outboxSignal.Notify();

            var response = new ReservationStatusResponse(
                reservation.Id,
                reservation.Status,
                "Yêu cầu đặt mượn đã được tiếp nhận (Transactional Outbox) và đưa vào hàng đợi xử lý bất đồng bộ.",
                correlationId,
                reservation.Priority);

            return Results.Accepted($"/reservations/{reservation.Id}", response);
        })
        .WithName("CreateReservation")
        .WithSummary("Gửi yêu cầu đặt mượn sách (bất đồng bộ qua Transactional Outbox & RabbitMQ)")
        .Produces<ReservationStatusResponse>(StatusCodes.Status202Accepted)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound);

        // GET /reservations/{id} - Tra cứu trạng thái yêu cầu đặt mượn
        group.MapGet("/{id:guid}", async (Guid id, LibraryDbContext db, ILogger<Program> logger) =>
        {
            logger.LogInformation("Handling GET /reservations/{Id}", id);

            var r = await db.Reservations
                .AsNoTracking()
                .Include(x => x.Book)
                .Include(x => x.User)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (r is null)
            {
                return Results.NotFound(new { message = $"Không tìm thấy yêu cầu đặt mượn với mã: {id}" });
            }

            var dto = new ReservationDto(
                r.Id,
                r.BookId,
                r.Book?.Title,
                r.UserId,
                r.User?.FullName,
                r.User?.StudentCode,
                r.Status,
                r.RejectReason,
                r.CorrelationId,
                r.CreatedAt,
                r.ProcessedAt,
                r.ExpiresAt,
                r.BorrowedAt,
                r.ReturnedAt,
                r.CancelledAt,
                r.Priority
            );

            return Results.Ok(dto);
        })
        .WithName("GetReservationById")
        .WithSummary("Tra cứu trạng thái yêu cầu đặt mượn")
        .Produces<ReservationDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // PUT /reservations/{id}/cancel - Độc giả hủy đặt chỗ (Pending/Reserved -> Cancelled, hoàn kho nguyên tử nếu đang Reserved)
        group.MapPut("/{id:guid}/cancel", async (
            Guid id,
            LibraryDbContext db,
            OutboxSignal outboxSignal,
            HttpContext httpContext,
            ILogger<Program> logger) =>
        {
            var correlationId = httpContext.Items[CorrelationIdMiddleware.HeaderKey]?.ToString();
            logger.LogInformation("[CorrelationId: {CorrelationId}] Handling PUT /reservations/{Id}/cancel", correlationId, id);

            var current = await db.Reservations
                .AsNoTracking()
                .Include(r => r.Book)
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (current is null)
            {
                return Results.NotFound(new { message = $"Không tìm thấy yêu cầu đặt mượn: {id}" });
            }

            if (current.Status != ReservationStatus.Pending && current.Status != ReservationStatus.Reserved)
            {
                return Results.BadRequest(new
                {
                    message = $"Chỉ có thể hủy yêu cầu ở trạng thái 'Pending' hoặc 'Reserved'. Trạng thái hiện tại: {current.Status}"
                });
            }

            var now = DateTime.UtcNow;
            var expectedStatus = (int)current.Status;
            var cancelledStatus = (int)ReservationStatus.Cancelled;

            await using var tx = await db.Database.BeginTransactionAsync();

            var updatedRows = await db.Database.ExecuteSqlInterpolatedAsync(
                $@"UPDATE ""Reservations""
                   SET ""Status"" = {cancelledStatus}, ""CancelledAt"" = {now}
                   WHERE ""Id"" = {id} AND ""Status"" = {expectedStatus}");

            if (updatedRows == 0)
            {
                await tx.RollbackAsync();
                return Results.Conflict(new { message = "Trạng thái yêu cầu đã thay đổi đồng thời. Vui lòng thử lại." });
            }

            if (current.Status == ReservationStatus.Reserved)
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $@"UPDATE ""Books""
                       SET ""AvailableCopies"" = CASE
                           WHEN ""AvailableCopies"" + 1 > ""TotalCopies"" THEN ""TotalCopies""
                           ELSE ""AvailableCopies"" + 1
                       END,
                       ""UpdatedAt"" = {now}
                       WHERE ""Id"" = {current.BookId}");
            }

            var availableAfter = await db.Books
                .AsNoTracking()
                .Where(b => b.Id == current.BookId)
                .Select(b => (int?)b.AvailableCopies)
                .FirstOrDefaultAsync();

            var domainEvt = new ReservationDomainEvent(
                EventId: Guid.NewGuid(),
                EventType: "ReservationCancelled",
                RoutingKey: "reservation.cancelled",
                ReservationId: current.Id,
                BookId: current.BookId,
                BookTitle: current.Book?.Title,
                UserId: current.UserId,
                UserName: current.User?.FullName,
                Status: ReservationStatus.Cancelled,
                RejectReason: null,
                AvailableCopies: availableAfter,
                Actor: current.User?.FullName ?? "Reader",
                Summary: $"Độc giả hủy yêu cầu đặt sách '{current.Book?.Title}'.",
                CorrelationId: correlationId ?? current.CorrelationId,
                OccurredAtUtc: now,
                Priority: current.Priority);

            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = domainEvt.EventId,
                EventType = domainEvt.EventType,
                Destination = RabbitMqTopology.DomainEventsExchange,
                RoutingKey = domainEvt.RoutingKey,
                Payload = JsonSerializer.Serialize(domainEvt, JsonOptions),
                Priority = (byte)Math.Clamp(current.Priority, 1, RabbitMqTopology.MaxPriority),
                CorrelationId = domainEvt.CorrelationId,
                CreatedAtUtc = now
            });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            outboxSignal.Notify();

            return Results.Ok(new ReservationStatusResponse(
                id,
                ReservationStatus.Cancelled,
                "Đã hủy yêu cầu đặt mượn thành công.",
                correlationId ?? current.CorrelationId,
                current.Priority));
        })
        .WithName("CancelReservation")
        .WithSummary("Độc giả hủy yêu cầu đặt mượn (hoàn lại bản khả dụng nếu đã giữ chỗ)")
        .Produces<ReservationStatusResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        // PUT /reservations/{id}/borrow - Thủ thư xác nhận giao sách (Reserved -> Borrowed)
        group.MapPut("/{id:guid}/borrow", async (
            Guid id,
            LibraryDbContext db,
            OutboxSignal outboxSignal,
            HttpContext httpContext,
            ILogger<Program> logger) =>
        {
            var correlationId = httpContext.Items[CorrelationIdMiddleware.HeaderKey]?.ToString();
            logger.LogInformation("[CorrelationId: {CorrelationId}] Handling PUT /reservations/{Id}/borrow", correlationId, id);

            var current = await db.Reservations
                .AsNoTracking()
                .Include(r => r.Book)
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (current is null)
            {
                return Results.NotFound(new { message = $"Không tìm thấy yêu cầu đặt mượn: {id}" });
            }

            if (current.Status != ReservationStatus.Reserved)
            {
                return Results.BadRequest(new
                {
                    message = $"Chỉ có thể chuyển sang 'Borrowed' khi yêu cầu ở trạng thái 'Reserved'. Trạng thái hiện tại: {current.Status}"
                });
            }

            var now = DateTime.UtcNow;
            if (current.ExpiresAt.HasValue && current.ExpiresAt.Value < now)
            {
                return Results.BadRequest(new { message = "Yêu cầu giữ chỗ đã hết hạn, không thể giao sách." });
            }

            var reservedStatus = (int)ReservationStatus.Reserved;
            var borrowedStatus = (int)ReservationStatus.Borrowed;

            await using var tx = await db.Database.BeginTransactionAsync();
            var updatedRows = await db.Database.ExecuteSqlInterpolatedAsync(
                $@"UPDATE ""Reservations""
                   SET ""Status"" = {borrowedStatus}, ""BorrowedAt"" = {now}
                   WHERE ""Id"" = {id} AND ""Status"" = {reservedStatus} AND (""ExpiresAt"" IS NULL OR ""ExpiresAt"" >= {now})");

            if (updatedRows == 0)
            {
                await tx.RollbackAsync();
                return Results.Conflict(new { message = "Trạng thái yêu cầu đã thay đổi hoặc đã hết hạn giữ chỗ." });
            }

            var availableAfter = await db.Books
                .AsNoTracking()
                .Where(b => b.Id == current.BookId)
                .Select(b => (int?)b.AvailableCopies)
                .FirstOrDefaultAsync();

            var domainEvt = new ReservationDomainEvent(
                EventId: Guid.NewGuid(),
                EventType: "ReservationBorrowed",
                RoutingKey: "reservation.borrowed",
                ReservationId: current.Id,
                BookId: current.BookId,
                BookTitle: current.Book?.Title,
                UserId: current.UserId,
                UserName: current.User?.FullName,
                Status: ReservationStatus.Borrowed,
                RejectReason: null,
                AvailableCopies: availableAfter,
                Actor: httpContext.User.Identity?.Name ?? "Librarian",
                Summary: $"Thủ thư xác nhận giao sách '{current.Book?.Title}' cho {current.User?.FullName}.",
                CorrelationId: correlationId ?? current.CorrelationId,
                OccurredAtUtc: now,
                Priority: current.Priority);

            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = domainEvt.EventId,
                EventType = domainEvt.EventType,
                Destination = RabbitMqTopology.DomainEventsExchange,
                RoutingKey = domainEvt.RoutingKey,
                Payload = JsonSerializer.Serialize(domainEvt, JsonOptions),
                Priority = (byte)Math.Clamp(current.Priority, 1, RabbitMqTopology.MaxPriority),
                CorrelationId = domainEvt.CorrelationId,
                CreatedAtUtc = now
            });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            outboxSignal.Notify();

            logger.LogInformation("Reservation {Id} updated to BORROWED", id);
            return Results.Ok(new ReservationStatusResponse(
                id,
                ReservationStatus.Borrowed,
                "Đã giao sách cho độc giả thành công.",
                correlationId ?? current.CorrelationId,
                current.Priority));
        })
        .RequireAuthorization(LibrarianAuthConstants.PolicyName)
        .WithName("BorrowReservation")
        .WithSummary("Thủ thư xác nhận giao sách cho độc giả (Reserved -> Borrowed)")
        .Produces<ReservationStatusResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        // PUT /reservations/{id}/return - Độc giả trả sách (Atomic SQL chống Lost Update - Vá BUG-06)
        group.MapPut("/{id:guid}/return", async (
            Guid id,
            LibraryDbContext db,
            OutboxSignal outboxSignal,
            HttpContext httpContext,
            ILogger<Program> logger) =>
        {
            var correlationId = httpContext.Items[CorrelationIdMiddleware.HeaderKey]?.ToString();
            logger.LogInformation("[CorrelationId: {CorrelationId}] Handling PUT /reservations/{Id}/return", correlationId, id);

            var current = await db.Reservations
                .AsNoTracking()
                .Include(r => r.Book)
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (current is null)
            {
                return Results.NotFound(new { message = $"Không tìm thấy yêu cầu đặt mượn: {id}" });
            }

            if (current.Status != ReservationStatus.Borrowed)
            {
                return Results.BadRequest(new
                {
                    message = $"Chỉ có thể chuyển sang 'Returned' khi yêu cầu ở trạng thái 'Borrowed'. Trạng thái hiện tại: {current.Status}"
                });
            }

            var now = DateTime.UtcNow;
            var borrowedStatus = (int)ReservationStatus.Borrowed;
            var returnedStatus = (int)ReservationStatus.Returned;

            await using var tx = await db.Database.BeginTransactionAsync();

            var updatedRows = await db.Database.ExecuteSqlInterpolatedAsync(
                $@"UPDATE ""Reservations""
                   SET ""Status"" = {returnedStatus}, ""ReturnedAt"" = {now}
                   WHERE ""Id"" = {id} AND ""Status"" = {borrowedStatus}");

            if (updatedRows == 0)
            {
                await tx.RollbackAsync();
                return Results.Conflict(new { message = "Yêu cầu này đã được hoàn trả hoặc thay đổi trạng thái." });
            }

            // Atomic SQL Update hoàn kho chống Lost Update khi chạy song song với Worker
            await db.Database.ExecuteSqlInterpolatedAsync(
                $@"UPDATE ""Books""
                   SET ""AvailableCopies"" = CASE
                       WHEN ""AvailableCopies"" + 1 > ""TotalCopies"" THEN ""TotalCopies""
                       ELSE ""AvailableCopies"" + 1
                   END,
                   ""UpdatedAt"" = {now}
                   WHERE ""Id"" = {current.BookId}");

            var availableAfter = await db.Books
                .AsNoTracking()
                .Where(b => b.Id == current.BookId)
                .Select(b => (int?)b.AvailableCopies)
                .FirstOrDefaultAsync();

            var domainEvt = new ReservationDomainEvent(
                EventId: Guid.NewGuid(),
                EventType: "ReservationReturned",
                RoutingKey: "reservation.returned",
                ReservationId: current.Id,
                BookId: current.BookId,
                BookTitle: current.Book?.Title,
                UserId: current.UserId,
                UserName: current.User?.FullName,
                Status: ReservationStatus.Returned,
                RejectReason: null,
                AvailableCopies: availableAfter,
                Actor: httpContext.User.Identity?.Name ?? "Librarian",
                Summary: $"Thủ thư ghi nhận trả sách '{current.Book?.Title}' từ {current.User?.FullName}.",
                CorrelationId: correlationId ?? current.CorrelationId,
                OccurredAtUtc: now,
                Priority: current.Priority);

            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = domainEvt.EventId,
                EventType = domainEvt.EventType,
                Destination = RabbitMqTopology.DomainEventsExchange,
                RoutingKey = domainEvt.RoutingKey,
                Payload = JsonSerializer.Serialize(domainEvt, JsonOptions),
                Priority = (byte)Math.Clamp(current.Priority, 1, RabbitMqTopology.MaxPriority),
                CorrelationId = domainEvt.CorrelationId,
                CreatedAtUtc = now
            });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            outboxSignal.Notify();

            logger.LogInformation("Reservation {Id} updated to RETURNED. Book {BookId} AvailableCopies={Available}.", id, current.BookId, availableAfter);
            return Results.Ok(new ReservationStatusResponse(
                id,
                ReservationStatus.Returned,
                "Đã ghi nhận trả sách và hoàn lại số bản khả dụng nguyên tử.",
                correlationId ?? current.CorrelationId,
                current.Priority));
        })
        .RequireAuthorization(LibrarianAuthConstants.PolicyName)
        .WithName("ReturnReservation")
        .WithSummary("Thủ thư ghi nhận trả sách (Borrowed -> Returned, hoàn kho nguyên tử)")
        .Produces<ReservationStatusResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        return group;
    }

    public static RouteGroupBuilder MapUserEndpoints(this RouteGroupBuilder group)
    {
        // GET /users - Danh sách độc giả động
        group.MapGet("/", async (LibraryDbContext db, string? role) =>
        {
            var query = db.Users.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(role))
            {
                query = query.Where(u => u.Role == role);
            }

            var users = await query
                .OrderBy(u => u.StudentCode)
                .Select(u => new UserDto(u.Id, u.FullName, u.Email, u.StudentCode, u.Role))
                .ToListAsync();

            return Results.Ok(users);
        })
        .WithName("GetUsers")
        .WithSummary("Tra cứu danh sách người dùng / độc giả trong hệ thống")
        .Produces<List<UserDto>>(StatusCodes.Status200OK);

        // GET /users/{userId}/reservations - Tra cứu danh sách sách đang mượn hoặc đã đặt của 1 người dùng
        group.MapGet("/{userId:guid}/reservations", async (
            Guid userId,
            ReservationStatus? status,
            LibraryDbContext db,
            ILogger<Program> logger) =>
        {
            logger.LogInformation("Handling GET /users/{UserId}/reservations", userId);

            var userExists = await db.Users.AnyAsync(u => u.Id == userId);
            if (!userExists)
            {
                return Results.NotFound(new { message = $"Không tìm thấy người dùng với mã: {userId}" });
            }

            var query = db.Reservations
                .AsNoTracking()
                .Include(r => r.Book)
                .Include(r => r.User)
                .Where(r => r.UserId == userId);

            if (status.HasValue)
            {
                query = query.Where(r => r.Status == status.Value);
            }

            var list = await query
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new ReservationDto(
                    r.Id,
                    r.BookId,
                    r.Book != null ? r.Book.Title : null,
                    r.UserId,
                    r.User != null ? r.User.FullName : null,
                    r.User != null ? r.User.StudentCode : null,
                    r.Status,
                    r.RejectReason,
                    r.CorrelationId,
                    r.CreatedAt,
                    r.ProcessedAt,
                    r.ExpiresAt,
                    r.BorrowedAt,
                    r.ReturnedAt,
                    r.CancelledAt,
                    r.Priority
                ))
                .ToListAsync();

            return Results.Ok(list);
        })
        .WithName("GetUserReservations")
        .WithSummary("Tra cứu danh sách sách đang mượn hoặc đã đặt của một người dùng")
        .Produces<List<ReservationDto>>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        return group;
    }
}
