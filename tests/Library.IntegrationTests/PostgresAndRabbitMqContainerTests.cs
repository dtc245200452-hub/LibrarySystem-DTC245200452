using Library.Contracts.Enums;
using Library.Data;
using Library.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace Library.IntegrationTests;

/// <summary>
/// Kiem thu tich hop tren ha tang THAT (PostgreSQL 17 + RabbitMQ 4) bang Testcontainers.
/// Chay bang: dotnet test tests/Library.IntegrationTests/Library.IntegrationTests.csproj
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

        // CHECK constraint: AvailableCopies khong duoc < 0
        await Assert.ThrowsAsync<Npgsql.PostgresException>(async () =>
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $@"UPDATE ""Books"" SET ""AvailableCopies"" = -1 WHERE ""Id"" = {LibraryDbContext.SeedBook1Id}");
        });

        // CHECK constraint: Priority chi nam trong 1..3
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
    public void RealRabbitMq_ShouldExposeValidAmqpConnectionString()
    {
        var connStr = _rabbitmq.GetConnectionString();
        Assert.False(string.IsNullOrWhiteSpace(connStr));
        Assert.StartsWith("amqp://", connStr, StringComparison.OrdinalIgnoreCase);
    }
}
