using Library.Contracts.Enums;
using Library.Contracts.Events;
using Library.Data;
using Library.Data.Entities;
using Library.Worker;
using Library.Worker.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Library.Tests;

public class HoldExpirationSweeperTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _provider;
    private readonly FakeWorkerEventPublisher _publisher = new();

    private sealed class FakeWorkerEventPublisher : IWorkerEventPublisher
    {
        public List<ReservationDomainEvent> Published { get; } = new();

        public Task PublishDomainEventAsync(ReservationDomainEvent evt, CancellationToken ct = default)
        {
            Published.Add(evt);
            return Task.CompletedTask;
        }
    }

    public HoldExpirationSweeperTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var services = new ServiceCollection();
        services.AddDbContext<LibraryDbContext>(opt => opt.UseSqlite(_connection));
        _provider = services.BuildServiceProvider();

        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        db.Database.EnsureCreated();
    }

    private HoldExpirationSweeper CreateSweeper()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Reservation:ExpirationSweepSeconds"] = "5"
        }).Build();

        return new HoldExpirationSweeper(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            _publisher,
            config,
            NullLogger<HoldExpirationSweeper>.Instance);
    }

    [Fact]
    public async Task SweepExpiredReservationsAsync_ShouldExpireOverdueHoldAndRestoreInventoryAtomically()
    {
        var reservationId = Guid.NewGuid();
        int initialAvailable;

        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            var book = await db.Books.FirstAsync(b => b.Id == LibraryDbContext.SeedBook1Id);
            book.AvailableCopies = book.TotalCopies - 1;
            initialAvailable = book.AvailableCopies;

            db.Reservations.Add(new Reservation
            {
                Id = reservationId,
                BookId = book.Id,
                UserId = LibraryDbContext.SeedUser1Id,
                Status = ReservationStatus.Reserved,
                Priority = 2,
                CorrelationId = "sweep-expired-1",
                ExpiresAt = DateTime.UtcNow.AddMinutes(-10)
            });
            await db.SaveChangesAsync();
        }

        var sweeper = CreateSweeper();
        await sweeper.SweepExpiredReservationsAsync(CancellationToken.None);

        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            var res = await db.Reservations.AsNoTracking().FirstAsync(r => r.Id == reservationId);
            var book = await db.Books.AsNoTracking().FirstAsync(b => b.Id == LibraryDbContext.SeedBook1Id);

            Assert.Equal(ReservationStatus.Expired, res.Status);
            Assert.False(string.IsNullOrWhiteSpace(res.RejectReason));
            Assert.Equal(initialAvailable + 1, book.AvailableCopies);
        }

        var evt = Assert.Single(_publisher.Published);
        Assert.Equal("ReservationExpired", evt.EventType);
        Assert.Equal("reservation.expired", evt.RoutingKey);
        Assert.Equal(reservationId, evt.ReservationId);
    }

    [Fact]
    public async Task SweepExpiredReservationsAsync_ShouldNotTouchFutureNonExpiredHold()
    {
        var reservationId = Guid.NewGuid();

        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            db.Reservations.Add(new Reservation
            {
                Id = reservationId,
                BookId = LibraryDbContext.SeedBook2Id,
                UserId = LibraryDbContext.SeedUser2Id,
                Status = ReservationStatus.Reserved,
                Priority = 1,
                CorrelationId = "sweep-active-1",
                ExpiresAt = DateTime.UtcNow.AddHours(12)
            });
            await db.SaveChangesAsync();
        }

        var sweeper = CreateSweeper();
        await sweeper.SweepExpiredReservationsAsync(CancellationToken.None);

        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            var res = await db.Reservations.AsNoTracking().FirstAsync(r => r.Id == reservationId);
            Assert.Equal(ReservationStatus.Reserved, res.Status);
        }

        Assert.Empty(_publisher.Published);
    }

    [Fact]
    public async Task SweepExpiredReservationsAsync_ShouldClampAvailableCopiesToTotalCopies()
    {
        var reservationId = Guid.NewGuid();
        int totalCopies;

        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            var book = await db.Books.FirstAsync(b => b.Id == LibraryDbContext.SeedBook3Id);
            book.AvailableCopies = book.TotalCopies;
            totalCopies = book.TotalCopies;

            db.Reservations.Add(new Reservation
            {
                Id = reservationId,
                BookId = book.Id,
                UserId = LibraryDbContext.SeedUser3Id,
                Status = ReservationStatus.Reserved,
                Priority = 3,
                CorrelationId = "sweep-clamp-1",
                ExpiresAt = DateTime.UtcNow.AddMinutes(-5)
            });
            await db.SaveChangesAsync();
        }

        var sweeper = CreateSweeper();
        await sweeper.SweepExpiredReservationsAsync(CancellationToken.None);

        using (var scope = _provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            var book = await db.Books.AsNoTracking().FirstAsync(b => b.Id == LibraryDbContext.SeedBook3Id);
            Assert.Equal(totalCopies, book.AvailableCopies);
        }
    }

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }
}
