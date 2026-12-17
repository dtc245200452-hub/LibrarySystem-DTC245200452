using Library.Contracts.Enums;
using Library.Contracts.Events;
using Library.Data;
using Library.Data.Entities;
using Library.Worker.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Library.Tests;

public class ReservationProcessorTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<LibraryDbContext> _dbOptions;
    private readonly IConfiguration _config;

    public ReservationProcessorTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _dbOptions = new DbContextOptionsBuilder<LibraryDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var db = new LibraryDbContext(_dbOptions);
        db.Database.EnsureCreated();

        _config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Reservation:HoldDurationSeconds"] = "1800",
                ["Reservation:MaxActiveBooksPerUser"] = "5"
            })
            .Build();
    }

    [Fact]
    public async Task ProcessAsync_WhenCopiesAvailable_ShouldReserveAndDecrementAtomically()
    {
        using var db = new LibraryDbContext(_dbOptions);
        var resId = Guid.NewGuid();
        db.Reservations.Add(new Reservation
        {
            Id = resId,
            BookId = LibraryDbContext.SeedBook3Id, // 1/1 copy
            UserId = LibraryDbContext.SeedUser1Id,
            Status = ReservationStatus.Pending,
            CorrelationId = "test-corr-1"
        });
        await db.SaveChangesAsync();

        var processor = new ReservationProcessor(db, _config, NullLogger<ReservationProcessor>.Instance);
        var evt = new ReservationCreatedEvent(Guid.NewGuid(), resId, LibraryDbContext.SeedBook3Id, LibraryDbContext.SeedUser1Id, "test-corr-1", DateTime.UtcNow);

        var domainEvt = await processor.ProcessAsync(evt);

        Assert.NotNull(domainEvt);
        Assert.Equal(ReservationStatus.Reserved, domainEvt!.Status);
        Assert.Equal("reservation.reserved", domainEvt.RoutingKey);
        Assert.Equal(0, domainEvt.AvailableCopies);

        var updatedBook = await db.Books.AsNoTracking().FirstAsync(b => b.Id == LibraryDbContext.SeedBook3Id);
        var updatedRes = await db.Reservations.AsNoTracking().FirstAsync(r => r.Id == resId);
        Assert.Equal(0, updatedBook.AvailableCopies);
        Assert.Equal(ReservationStatus.Reserved, updatedRes.Status);
        Assert.NotNull(updatedRes.ExpiresAt);
    }

    [Fact]
    public async Task ProcessAsync_DuplicateMessageId_ShouldBeIdempotentAndNotDecrementTwice()
    {
        using var db = new LibraryDbContext(_dbOptions);
        var resId = Guid.NewGuid();
        var msgId = Guid.NewGuid();
        db.Reservations.Add(new Reservation
        {
            Id = resId,
            BookId = LibraryDbContext.SeedBook1Id, // 3/3 copies
            UserId = LibraryDbContext.SeedUser1Id,
            Status = ReservationStatus.Pending,
            CorrelationId = "test-idem-1"
        });
        await db.SaveChangesAsync();

        var processor = new ReservationProcessor(db, _config, NullLogger<ReservationProcessor>.Instance);
        var evt = new ReservationCreatedEvent(msgId, resId, LibraryDbContext.SeedBook1Id, LibraryDbContext.SeedUser1Id, "test-idem-1", DateTime.UtcNow);

        var first = await processor.ProcessAsync(evt);
        var second = await processor.ProcessAsync(evt);

        Assert.NotNull(first);
        Assert.Null(second); // Skipped by ProcessedMessages idempotency

        var book = await db.Books.AsNoTracking().FirstAsync(b => b.Id == LibraryDbContext.SeedBook1Id);
        Assert.Equal(2, book.AvailableCopies); // Decremented exactly once
    }

    [Fact]
    public async Task ProcessAsync_WhenNoCopiesLeft_ShouldRejectWithoutNegativeInventory()
    {
        using var db = new LibraryDbContext(_dbOptions);
        var res1 = Guid.NewGuid();
        var res2 = Guid.NewGuid();
        db.Reservations.AddRange(
            new Reservation { Id = res1, BookId = LibraryDbContext.SeedBook3Id, UserId = LibraryDbContext.SeedUser1Id, Status = ReservationStatus.Pending },
            new Reservation { Id = res2, BookId = LibraryDbContext.SeedBook3Id, UserId = LibraryDbContext.SeedUser2Id, Status = ReservationStatus.Pending }
        );
        await db.SaveChangesAsync();

        var processor = new ReservationProcessor(db, _config, NullLogger<ReservationProcessor>.Instance);
        var evt1 = await processor.ProcessAsync(new ReservationCreatedEvent(Guid.NewGuid(), res1, LibraryDbContext.SeedBook3Id, LibraryDbContext.SeedUser1Id, "c1", DateTime.UtcNow));
        var evt2 = await processor.ProcessAsync(new ReservationCreatedEvent(Guid.NewGuid(), res2, LibraryDbContext.SeedBook3Id, LibraryDbContext.SeedUser2Id, "c2", DateTime.UtcNow));

        Assert.Equal(ReservationStatus.Reserved, evt1!.Status);
        Assert.Equal(ReservationStatus.Rejected, evt2!.Status);
        Assert.Contains("hết bản khả dụng", evt2.RejectReason!);

        var book = await db.Books.AsNoTracking().FirstAsync(b => b.Id == LibraryDbContext.SeedBook3Id);
        Assert.Equal(0, book.AvailableCopies);
    }

    [Fact]
    public async Task ProcessAsync_DuplicateActiveBookForSameUser_ShouldReject()
    {
        using var db = new LibraryDbContext(_dbOptions);
        var res1 = Guid.NewGuid();
        var res2 = Guid.NewGuid();
        db.Reservations.AddRange(
            new Reservation { Id = res1, BookId = LibraryDbContext.SeedBook1Id, UserId = LibraryDbContext.SeedUser1Id, Status = ReservationStatus.Pending },
            new Reservation { Id = res2, BookId = LibraryDbContext.SeedBook1Id, UserId = LibraryDbContext.SeedUser1Id, Status = ReservationStatus.Pending }
        );
        await db.SaveChangesAsync();

        var processor = new ReservationProcessor(db, _config, NullLogger<ReservationProcessor>.Instance);
        var evt1 = await processor.ProcessAsync(new ReservationCreatedEvent(Guid.NewGuid(), res1, LibraryDbContext.SeedBook1Id, LibraryDbContext.SeedUser1Id, "dup1", DateTime.UtcNow));
        var evt2 = await processor.ProcessAsync(new ReservationCreatedEvent(Guid.NewGuid(), res2, LibraryDbContext.SeedBook1Id, LibraryDbContext.SeedUser1Id, "dup2", DateTime.UtcNow));

        Assert.Equal(ReservationStatus.Reserved, evt1!.Status);
        Assert.Equal(ReservationStatus.Rejected, evt2!.Status);
        Assert.Contains("đang giữ chỗ hoặc đang mượn", evt2.RejectReason!);
    }

    [Fact]
    public async Task ProcessAsync_ExceedingMaxFiveActiveBooks_ShouldRejectSixthBook()
    {
        using var db = new LibraryDbContext(_dbOptions);
        var bookIds = new[]
        {
            LibraryDbContext.SeedBook1Id,
            LibraryDbContext.SeedBook2Id,
            LibraryDbContext.SeedBook3Id,
            LibraryDbContext.SeedBook4Id,
            LibraryDbContext.SeedBook5Id,
            LibraryDbContext.SeedBook6Id
        };

        var processor = new ReservationProcessor(db, _config, NullLogger<ReservationProcessor>.Instance);
        ReservationDomainEvent? lastEvent = null;

        for (int i = 0; i < bookIds.Length; i++)
        {
            var rId = Guid.NewGuid();
            db.Reservations.Add(new Reservation
            {
                Id = rId,
                BookId = bookIds[i],
                UserId = LibraryDbContext.SeedUser1Id,
                Status = ReservationStatus.Pending
            });
            await db.SaveChangesAsync();

            lastEvent = await processor.ProcessAsync(
                new ReservationCreatedEvent(Guid.NewGuid(), rId, bookIds[i], LibraryDbContext.SeedUser1Id, $"lim-{i}", DateTime.UtcNow));

            if (i < 5)
            {
                Assert.Equal(ReservationStatus.Reserved, lastEvent!.Status);
            }
        }

        Assert.NotNull(lastEvent);
        Assert.Equal(ReservationStatus.Rejected, lastEvent!.Status);
        Assert.Contains("giới hạn tối đa 5", lastEvent.RejectReason!);
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
