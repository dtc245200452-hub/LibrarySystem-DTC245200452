using Library.Contracts.Enums;
using Library.Contracts.Events;
using Library.Data;
using Library.Worker.Services;
using Microsoft.EntityFrameworkCore;

namespace Library.Worker;

public sealed class HoldExpirationSweeper : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IWorkerEventPublisher _eventPublisher;
    private readonly IConfiguration _config;
    private readonly ILogger<HoldExpirationSweeper> _logger;

    public HoldExpirationSweeper(
        IServiceScopeFactory scopeFactory,
        IWorkerEventPublisher eventPublisher,
        IConfiguration config,
        ILogger<HoldExpirationSweeper> logger)
    {
        _scopeFactory = scopeFactory;
        _eventPublisher = eventPublisher;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var sweepSeconds = Math.Max(5, _config.GetValue<int?>("Reservation:ExpirationSweepSeconds") ?? 15);
        _logger.LogInformation("HoldExpirationSweeper started (interval={Interval}s).", sweepSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepExpiredReservationsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "HoldExpirationSweeper encountered an error.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(sweepSeconds), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public async Task SweepExpiredReservationsAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var now = DateTime.UtcNow;

        var expiredList = await db.Reservations
            .AsNoTracking()
            .Include(r => r.Book)
            .Include(r => r.User)
            .Where(r => r.Status == ReservationStatus.Reserved && r.ExpiresAt != null && r.ExpiresAt <= now)
            .Take(20)
            .ToListAsync(ct);

        if (expiredList.Count == 0)
        {
            return;
        }

        var reservedInt = (int)ReservationStatus.Reserved;
        var expiredInt = (int)ReservationStatus.Expired;

        foreach (var item in expiredList)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var updated = await db.Database.ExecuteSqlInterpolatedAsync(
                $@"UPDATE ""Reservations""
                   SET ""Status"" = {expiredInt}, ""RejectReason"" = {"Hết thời gian giữ chỗ, hệ thống tự động thu hồi sách."}
                   WHERE ""Id"" = {item.Id} AND ""Status"" = {reservedInt}",
                ct);

            if (updated == 1)
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $@"UPDATE ""Books""
                       SET ""AvailableCopies"" = CASE
                           WHEN ""AvailableCopies"" + 1 > ""TotalCopies"" THEN ""TotalCopies""
                           ELSE ""AvailableCopies"" + 1
                       END,
                       ""UpdatedAt"" = {now}
                       WHERE ""Id"" = {item.BookId}",
                    ct);

                await tx.CommitAsync(ct);

                var availableAfter = await db.Books
                    .AsNoTracking()
                    .Where(b => b.Id == item.BookId)
                    .Select(b => (int?)b.AvailableCopies)
                    .FirstOrDefaultAsync(ct);

                _logger.LogInformation(
                    "[CorrelationId: {CorrelationId}] Auto-expired Reservation {ReservationId} and restored Book {BookId} copy.",
                    item.CorrelationId, item.Id, item.BookId);

                var domainEvt = new ReservationDomainEvent(
                    EventId: Guid.NewGuid(),
                    EventType: "ReservationExpired",
                    RoutingKey: "reservation.expired",
                    ReservationId: item.Id,
                    BookId: item.BookId,
                    BookTitle: item.Book?.Title,
                    UserId: item.UserId,
                    UserName: item.User?.FullName,
                    Status: ReservationStatus.Expired,
                    RejectReason: "Hết thời gian giữ chỗ, hệ thống tự động thu hồi sách.",
                    AvailableCopies: availableAfter,
                    Actor: "HoldExpirationSweeper",
                    Summary: $"Tự động thu hồi giữ chỗ quá hạn cho sách '{item.Book?.Title}'.",
                    CorrelationId: item.CorrelationId,
                    OccurredAtUtc: now,
                    Priority: item.Priority);

                await _eventPublisher.PublishDomainEventAsync(domainEvt, ct);
            }
            else
            {
                await tx.RollbackAsync(ct);
            }
        }
    }
}
