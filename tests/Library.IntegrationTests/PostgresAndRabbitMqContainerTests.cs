using System.Text;
using Library.Contracts.Enums;
using Library.Contracts.Events;
using Library.Contracts.Messaging;
using Library.Data;
using Library.Data.Entities;
using Library.Worker.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace Library.IntegrationTests;

/// <summary>
/// Kiểm thử tích hợp trên hạ tầng THẬT (PostgreSQL 17 + RabbitMQ 4) bằng Testcontainers.
/// Chạy bằng: dotnet test tests/Library.IntegrationTests/Library.IntegrationTests.csproj -c Release
/// </summary>
public class PostgresAndRabbitMqContainerTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine")
        .WithDatabase("librarydb_test")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    private readonly RabbitMqContainer _rabbitmq = new RabbitMqBuilder()
        .WithImage("rabbitmq:4-management-alpine")
        .WithUsername("guest")
        .WithPassword("guest")
        .Build();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbitmq.StartAsync());
    }

    public async Task DisposeAsync()
    {
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _rabbitmq.DisposeAsync().AsTask());
    }

    [Fact]
    public async Task RealPostgres_MigrationsAndCheckConstraints_ShouldRejectInvalidPriorityAndNegativeCopies()
    {
        var options = new DbContextOptionsBuilder<LibraryDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;

        await using var db = new LibraryDbContext(options);
        await db.Database.MigrateAsync();

        var books = await db.Books.AsNoTracking().ToListAsync();
        Assert.True(books.Count >= 8);

        await Assert.ThrowsAsync<Npgsql.PostgresException>(async () =>
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $@"UPDATE ""Books"" SET ""AvailableCopies"" = -1 WHERE ""Id"" = {LibraryDbContext.SeedBook1Id}");
        });

        var badRes = new Reservation
        {
            Id = Guid.NewGuid(),
            BookId = LibraryDbContext.SeedBook1Id,
            UserId = LibraryDbContext.SeedUser1Id,
            Status = ReservationStatus.Pending,
            Priority = 9
        };
        db.Reservations.Add(badRes);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task RealPostgres_ConcurrentReservations_ShouldAllowExactlyOneWinnerAndNeverGoNegative()
    {
        var options = new DbContextOptionsBuilder<LibraryDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;

        var testBookId = Guid.NewGuid();
        var userIds = new List<Guid>();
        var reservationIds = new List<Guid>();

        await using (var setupDb = new LibraryDbContext(options))
        {
            await setupDb.Database.MigrateAsync();

            setupDb.Books.Add(new Book
            {
                Id = testBookId,
                Title = "Concurrency Stress Book",
                Author = "ICTU Test",
                Isbn = $"978-604-999-{Random.Shared.Next(1000, 9999)}",
                Category = "Distributed Systems",
                PublishYear = 2026,
                TotalCopies = 1,
                AvailableCopies = 1
            });

            for (int i = 0; i < 8; i++)
            {
                var uid = Guid.NewGuid();
                var rid = Guid.NewGuid();
                userIds.Add(uid);
                reservationIds.Add(rid);

                setupDb.Users.Add(new User
                {
                    Id = uid,
                    StudentCode = $"RACE{i:D4}",
                    FullName = $"Reader Race {i}",
                    Email = $"race{i}@ictu.edu.vn",
                    Role = "Reader"
                });
                setupDb.Reservations.Add(new Reservation
                {
                    Id = rid,
                    BookId = testBookId,
                    UserId = uid,
                    Status = ReservationStatus.Pending,
                    Priority = (byte)((i % 3) + 1),
                    CorrelationId = $"tc-race-{i}"
                });
            }

            await setupDb.SaveChangesAsync();
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Reservation:HoldDurationSeconds"] = "1800",
                ["Reservation:MaxActiveBooksPerUser"] = "5"
            })
            .Build();

        // Fire 8 concurrent ReservationProcessor invocations against real PostgreSQL 17
        var tasks = Enumerable.Range(0, 8).Select(async i =>
        {
            await using var db = new LibraryDbContext(options);
            var processor = new ReservationProcessor(db, config, NullLogger<ReservationProcessor>.Instance);
            var evt = new ReservationCreatedEvent(
                Guid.NewGuid(),
                reservationIds[i],
                testBookId,
                userIds[i],
                $"tc-race-{i}",
                DateTime.UtcNow);

            return await processor.ProcessAsync(evt, CancellationToken.None);
        });

        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, results.Count(r => r?.Status == ReservationStatus.Reserved));
        Assert.Equal(7, results.Count(r => r?.Status == ReservationStatus.Rejected));

        await using var verifyDb = new LibraryDbContext(options);
        var finalBook = await verifyDb.Books.AsNoTracking().FirstAsync(b => b.Id == testBookId);
        Assert.Equal(0, finalBook.AvailableCopies);
    }

    [Fact]
    public async Task RealRabbitMq_WorkQueuePriorityAndDlqRouting_ShouldDeliverAndDeadLetterCorrectly()
    {
        var connStr = _rabbitmq.GetConnectionString();
        Assert.StartsWith("amqp://", connStr, StringComparison.OrdinalIgnoreCase);

        var factory = new ConnectionFactory { Uri = new Uri(connStr) };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        var workQueue = "tc-book-reservations";
        var dlq = RabbitMqTopology.GetDeadLetterQueue(workQueue);

        await channel.ExchangeDeclareAsync(RabbitMqTopology.DeadLetterExchange, ExchangeType.Direct, durable: true);
        await channel.QueueDeclareAsync(dlq, durable: true, exclusive: false, autoDelete: false);
        await channel.QueueBindAsync(dlq, RabbitMqTopology.DeadLetterExchange, dlq);

        var workArgs = RabbitMqTopology.CreateWorkQueueArguments(workQueue);
        await channel.QueueDeclareAsync(workQueue, durable: true, exclusive: false, autoDelete: false, arguments: workArgs);

        // Publish a priority=3 message and Nack(requeue: false) to verify DLQ routing
        var body = Encoding.UTF8.GetBytes("{\"test\":\"dlq-check\"}");
        var props = new BasicProperties { Persistent = true, Priority = 3 };
        await channel.BasicPublishAsync(string.Empty, workQueue, mandatory: false, basicProperties: props, body: body);

        var delivered = await channel.BasicGetAsync(workQueue, autoAck: false);
        Assert.NotNull(delivered);
        Assert.Equal((byte)3, delivered!.BasicProperties.Priority);

        await channel.BasicNackAsync(delivered.DeliveryTag, multiple: false, requeue: false);

        // Verify dead-lettered message landed in DLQ
        BasicGetResult? dlqMsg = null;
        for (int i = 0; i < 10 && dlqMsg is null; i++)
        {
            dlqMsg = await channel.BasicGetAsync(dlq, autoAck: true);
            if (dlqMsg is null) await Task.Delay(100);
        }

        Assert.NotNull(dlqMsg);
        Assert.Equal("{\"test\":\"dlq-check\"}", Encoding.UTF8.GetString(dlqMsg!.Body.ToArray()));
    }
}
