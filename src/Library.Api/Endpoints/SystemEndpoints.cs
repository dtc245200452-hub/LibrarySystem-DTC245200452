using Library.Api.Auth;
using Library.Contracts.DTOs;
using Library.Contracts.Enums;
using Library.Contracts.Serialization;
using Library.Data;
using Microsoft.EntityFrameworkCore;

namespace Library.Api.Endpoints;

public static class SystemEndpoints
{
    public static WebApplication MapSystemEndpoints(this WebApplication app)
    {
        // POST /auth/login - Cấp JWT Bearer Token cho Thủ thư
        app.MapPost("/auth/login", (LoginRequest request, JwtTokenService jwtService, ILogger<Program> logger) =>
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            {
                return Results.BadRequest(new { message = "Vui lòng nhập tên đăng nhập và mật khẩu." });
            }

            if (!jwtService.ValidateLibrarianCredentials(request.Username, request.Password))
            {
                logger.LogWarning("Failed librarian login attempt for username '{Username}'", LogSanitizer.Clean(request.Username));
                return Results.Unauthorized();
            }

            var (token, expiresAtUtc) = jwtService.GenerateLibrarianToken(request.Username);
            logger.LogInformation("Librarian '{Username}' authenticated via JWT.", LogSanitizer.Clean(request.Username));

            return Results.Ok(new LoginResponse(
                AccessToken: token,
                ExpiresAtUtc: expiresAtUtc,
                Role: LibrarianAuthConstants.LibrarianRole,
                DisplayName: "Thủ thư Thư viện ICTU"));
        })
        .WithTags("Auth")
        .WithName("LibrarianLogin")
        .WithSummary("Đăng nhập vai trò Thủ thư để nhận JWT Bearer Token")
        .Produces<LoginResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized);

        // GET /audit-logs - Tra cứu nhật ký kiểm toán sự kiện phân tán (Quyền Librarian)
        app.MapGet("/audit-logs", async (
            LibraryDbContext db,
            int limit = 50,
            string? correlationId = null) =>
        {
            limit = Math.Clamp(limit, 1, 200);
            var query = db.AuditLogs.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(correlationId))
            {
                var cid = correlationId.Trim();
                query = query.Where(a => a.CorrelationId == cid);
            }

            var logs = await query
                .OrderByDescending(a => a.OccurredAtUtc)
                .Take(limit)
                .Select(a => new AuditLogDto(
                    a.Id,
                    a.EventId,
                    a.EventType,
                    a.RoutingKey,
                    a.ReservationId,
                    a.BookId,
                    a.UserId,
                    a.Actor,
                    a.Summary,
                    a.CorrelationId,
                    a.OccurredAtUtc))
                .ToListAsync();

            return Results.Ok(logs);
        })
        .RequireAuthorization(LibrarianAuthConstants.PolicyName)
        .WithTags("Observability")
        .WithName("GetAuditLogs")
        .WithSummary("Tra cứu nhật ký sự kiện phân tán từ AuditEventSubscriber")
        .Produces<List<AuditLogDto>>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        // GET /stats - Thống kê tổng quan hệ thống (Quyền Librarian)
        app.MapGet("/stats", async (LibraryDbContext db) =>
        {
            var books = await db.Books.AsNoTracking().Select(b => new { b.TotalCopies, b.AvailableCopies }).ToListAsync();
            var totalUsers = await db.Users.AsNoTracking().CountAsync();
            var statusCounts = await db.Reservations
                .AsNoTracking()
                .GroupBy(r => r.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Status, x => x.Count);

            var pendingOutbox = await db.OutboxMessages.AsNoTracking().CountAsync(m => m.ProcessedAtUtc == null);
            var totalAudits = await db.AuditLogs.AsNoTracking().CountAsync();

            int GetCount(ReservationStatus st) => statusCounts.TryGetValue(st, out var c) ? c : 0;

            var dto = new LibraryStatsDto(
                TotalBooks: books.Count,
                TotalCopies: books.Sum(b => b.TotalCopies),
                AvailableCopies: books.Sum(b => b.AvailableCopies),
                TotalUsers: totalUsers,
                PendingReservations: GetCount(ReservationStatus.Pending),
                ReservedReservations: GetCount(ReservationStatus.Reserved),
                BorrowedReservations: GetCount(ReservationStatus.Borrowed),
                ReturnedReservations: GetCount(ReservationStatus.Returned),
                RejectedReservations: GetCount(ReservationStatus.Rejected),
                CancelledReservations: GetCount(ReservationStatus.Cancelled),
                ExpiredReservations: GetCount(ReservationStatus.Expired),
                PendingOutboxMessages: pendingOutbox,
                TotalAuditLogs: totalAudits,
                GeneratedAtUtc: DateTime.UtcNow);

            return Results.Ok(dto);
        })
        .RequireAuthorization(LibrarianAuthConstants.PolicyName)
        .WithTags("Observability")
        .WithName("GetLibraryStats")
        .WithSummary("Thống kê tổng quan kho sách, trạng thái đặt mượn, Outbox và Audit")
        .Produces<LibraryStatsDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }
}
