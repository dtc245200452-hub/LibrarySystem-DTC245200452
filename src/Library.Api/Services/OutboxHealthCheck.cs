using Library.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Library.Api.Services;

public sealed class OutboxHealthCheck : IHealthCheck
{
    private readonly IServiceScopeFactory _scopeFactory;

    public OutboxHealthCheck(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

            var pendingCount = await db.OutboxMessages
                .AsNoTracking()
                .CountAsync(m => m.ProcessedAtUtc == null, cancellationToken);

            var oldestPending = await db.OutboxMessages
                .AsNoTracking()
                .Where(m => m.ProcessedAtUtc == null)
                .OrderBy(m => m.CreatedAtUtc)
                .Select(m => (DateTime?)m.CreatedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);

            var data = new Dictionary<string, object>
            {
                ["pendingOutboxCount"] = pendingCount,
                ["oldestPendingUtc"] = oldestPending?.ToString("O") ?? "none"
            };

            if (pendingCount > 0 && oldestPending.HasValue && (DateTime.UtcNow - oldestPending.Value).TotalSeconds > 30)
            {
                return HealthCheckResult.Degraded(
                    $"Có {pendingCount} thông điệp Outbox đang chờ đẩy lên RabbitMQ quá 30 giây.",
                    data: data);
            }

            return HealthCheckResult.Healthy($"Outbox hoạt động bình thường ({pendingCount} đang chờ).", data);
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Không thể kiểm tra bảng OutboxMessages.", ex);
        }
    }
}
