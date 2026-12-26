using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Library.Api.Auth;
using Library.Api.Services;
using Library.Contracts.DTOs;
using Library.Contracts.Enums;
using Library.Contracts.Events;
using Library.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Library.Tests;

public sealed class FakeRabbitMqPublisher : IRabbitMqPublisher
{
    public List<ReservationDomainEvent> PublishedEvents { get; } = new();

    public Task PublishRawToQueueAsync(string queueName, string payloadJson, string? correlationId, string? messageId = null, byte priority = 1, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task PublishDomainEventAsync(ReservationDomainEvent domainEvent, CancellationToken ct = default)
    {
        PublishedEvents.Add(domainEvent);
        return Task.CompletedTask;
    }
}

public sealed class LibraryApiTestFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection;

    public LibraryApiTestFactory()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Testing:SkipStartupMigration", "true");
        builder.UseSetting("Testing:DisableBackgroundServices", "true");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<LibraryDbContext>>();
            services.RemoveAll<DbContextOptions<LibraryDbContext>>();
            services.RemoveAll<LibraryDbContext>();
            services.AddDbContext<LibraryDbContext>(opt => opt.UseSqlite(_connection));

            services.RemoveAll<IRabbitMqPublisher>();
            services.AddSingleton<IRabbitMqPublisher, FakeRabbitMqPublisher>();

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            db.Database.EnsureCreated();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
        }
    }
}

public class ApiIntegrationAndAuthTests : IClassFixture<LibraryApiTestFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly LibraryApiTestFactory _factory;
    private readonly HttpClient _client;

    public ApiIntegrationAndAuthTests(LibraryApiTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CorePublicEndpoints_ShouldWorkWithoutAuthAndReturnIctuSeedData()
    {
        var books = await _client.GetFromJsonAsync<List<BookListDto>>("/books", JsonOptions);
        Assert.NotNull(books);
        Assert.True(books!.Count >= 8);

        var detail = await _client.GetFromJsonAsync<BookDetailDto>($"/books/{LibraryDbContext.SeedBook3Id}", JsonOptions);
        Assert.NotNull(detail);
        Assert.Equal("The Pragmatic Programmer (20th Anniversary)", detail!.Title);

        var users = await _client.GetFromJsonAsync<List<UserDto>>("/users?role=Reader", JsonOptions);
        Assert.NotNull(users);
        Assert.Contains(users!, u => u.StudentCode == "DTC245200452" && u.FullName == "Nguyễn Tuấn Đạt");
        Assert.All(users!, u => Assert.StartsWith("DTC", u.StudentCode, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task PostReservation_ShouldReturn202WithStringEnumAndPersistOutboxMessage()
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/reservations")
        {
            Content = JsonContent.Create(new CreateReservationRequest(LibraryDbContext.SeedBook2Id, LibraryDbContext.SeedUser2Id))
        };
        req.Headers.Add("X-Correlation-Id", "xunit-corr-001");

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);

        var rawJson = await res.Content.ReadAsStringAsync();
        Assert.Contains("\"Pending\"", rawJson); // Verify string enum serialization, NOT integer 0

        var created = JsonSerializer.Deserialize<ReservationStatusResponse>(rawJson, JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(ReservationStatus.Pending, created!.Status);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var outbox = await db.OutboxMessages.AsNoTracking().FirstOrDefaultAsync(o => o.CorrelationId == "xunit-corr-001");
        Assert.NotNull(outbox);
        Assert.Null(outbox!.ProcessedAtUtc);
    }

    [Fact]
    public async Task LibrarianEndpoints_ShouldRejectUnauthenticatedAndAcceptJwtOrApiKey()
    {
        // 1. Without auth -> 401
        var unauthStats = await _client.GetAsync("/stats");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthStats.StatusCode);

        var unauthAudit = await _client.GetAsync("/audit-logs");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthAudit.StatusCode);

        // 2. With X-Api-Key -> 200
        using var apiKeyReq = new HttpRequestMessage(HttpMethod.Get, "/stats");
        apiKeyReq.Headers.Add(LibrarianAuthConstants.ApiKeyHeaderName, LibrarianAuthConstants.DefaultApiKey);
        var apiKeyRes = await _client.SendAsync(apiKeyReq);
        Assert.Equal(HttpStatusCode.OK, apiKeyRes.StatusCode);

        // 3. Login for JWT -> 200 and use Bearer token -> 200
        var loginRes = await _client.PostAsJsonAsync("/auth/login",
            new LoginRequest(LibrarianAuthConstants.DefaultUsername, LibrarianAuthConstants.DefaultPassword));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        var loginDto = await loginRes.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
        Assert.NotNull(loginDto);
        Assert.False(string.IsNullOrWhiteSpace(loginDto!.AccessToken));

        using var jwtReq = new HttpRequestMessage(HttpMethod.Get, "/audit-logs");
        jwtReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginDto.AccessToken);
        var jwtRes = await _client.SendAsync(jwtReq);
        Assert.Equal(HttpStatusCode.OK, jwtRes.StatusCode);
    }

    [Fact]
    public async Task StateMachine_BorrowAndReturnAndCancel_ShouldEnforceValidTransitions()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

        // Seed a Reserved record and decrement copy
        var resId = Guid.NewGuid();
        var book = await db.Books.FirstAsync(b => b.Id == LibraryDbContext.SeedBook4Id);
        var copiesBefore = book.AvailableCopies;
        book.AvailableCopies -= 1;
        db.Reservations.Add(new Library.Data.Entities.Reservation
        {
            Id = resId,
            BookId = book.Id,
            UserId = LibraryDbContext.SeedUser3Id,
            Status = ReservationStatus.Reserved,
            ExpiresAt = DateTime.UtcNow.AddMinutes(30),
            CorrelationId = "xunit-sm-1"
        });
        await db.SaveChangesAsync();

        // Return while Reserved -> 400 BadRequest
        using var badReturn = new HttpRequestMessage(HttpMethod.Put, $"/reservations/{resId}/return");
        badReturn.Headers.Add(LibrarianAuthConstants.ApiKeyHeaderName, LibrarianAuthConstants.DefaultApiKey);
        var badReturnRes = await _client.SendAsync(badReturn);
        Assert.Equal(HttpStatusCode.BadRequest, badReturnRes.StatusCode);

        // Borrow while Reserved -> 200 OK
        using var borrowReq = new HttpRequestMessage(HttpMethod.Put, $"/reservations/{resId}/borrow");
        borrowReq.Headers.Add(LibrarianAuthConstants.ApiKeyHeaderName, LibrarianAuthConstants.DefaultApiKey);
        var borrowRes = await _client.SendAsync(borrowReq);
        Assert.Equal(HttpStatusCode.OK, borrowRes.StatusCode);

        // Return while Borrowed -> 200 OK & restores inventory atomically
        using var returnReq = new HttpRequestMessage(HttpMethod.Put, $"/reservations/{resId}/return");
        returnReq.Headers.Add(LibrarianAuthConstants.ApiKeyHeaderName, LibrarianAuthConstants.DefaultApiKey);
        var returnRes = await _client.SendAsync(returnReq);
        Assert.Equal(HttpStatusCode.OK, returnRes.StatusCode);

        var bookAfter = await _client.GetFromJsonAsync<BookDetailDto>($"/books/{book.Id}", JsonOptions);
        Assert.Equal(copiesBefore, bookAfter!.AvailableCopies);
    }

    [Fact]
    public async Task PostReservation_WithPriority_ShouldPersistPriorityAndRejectOutOfRange()
    {
        // Valid priority = 3 (Khẩn)
        var validReq = new HttpRequestMessage(HttpMethod.Post, "/reservations")
        {
            Content = JsonContent.Create(new CreateReservationRequest(LibraryDbContext.SeedBook5Id, LibraryDbContext.SeedUser4Id, Priority: 3))
        };
        validReq.Headers.Add("X-Correlation-Id", "xunit-prio-3");

        var validRes = await _client.SendAsync(validReq);
        Assert.Equal(HttpStatusCode.Accepted, validRes.StatusCode);

        var created = await validRes.Content.ReadFromJsonAsync<ReservationStatusResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(3, created!.Priority);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            var resEntity = await db.Reservations.AsNoTracking().FirstAsync(r => r.Id == created.Id);
            var outboxEntity = await db.OutboxMessages.AsNoTracking().FirstAsync(o => o.CorrelationId == "xunit-prio-3");
            Assert.Equal(3, resEntity.Priority);
            Assert.Equal((byte)3, outboxEntity.Priority);
        }

        // Invalid priority = 9 -> 400 BadRequest
        var badRes = await _client.PostAsJsonAsync("/reservations",
            new CreateReservationRequest(LibraryDbContext.SeedBook5Id, LibraryDbContext.SeedUser4Id, Priority: 9));
        Assert.Equal(HttpStatusCode.BadRequest, badRes.StatusCode);
    }

    [Fact]
    public async Task GraphqlEndpoint_ShouldSupportFieldSelectionAuthZAndValidation()
    {
        // 1. Public books query without over-fetching
        var gqlRes = await _client.PostAsJsonAsync("/graphql", new
        {
            query = "{ books(availableOnly: true) { id title availableCopies } }"
        });
        Assert.Equal(HttpStatusCode.OK, gqlRes.StatusCode);

        var raw = await gqlRes.Content.ReadAsStringAsync();
        using (var doc = JsonDocument.Parse(raw))
        {
            var data = doc.RootElement.GetProperty("data");
            var firstBook = data.GetProperty("books")[0];
            Assert.True(firstBook.TryGetProperty("title", out _));
            Assert.False(firstBook.TryGetProperty("description", out _)); // No over-fetching
        }

        // 2. Anonymous query on protected 'summary' -> returns authorization error
        var unauthSummary = await _client.PostAsJsonAsync("/graphql", new { query = "{ summary { totalBooks } }" });
        Assert.Equal(HttpStatusCode.OK, unauthSummary.StatusCode);
        var unauthRaw = await unauthSummary.Content.ReadAsStringAsync();
        Assert.Contains("yêu cầu quyền Thủ thư", unauthRaw);

        // 3. Librarian query on 'summary' & 'users' -> succeeds
        using var libGqlReq = new HttpRequestMessage(HttpMethod.Post, "/graphql")
        {
            Content = JsonContent.Create(new { query = "{ summary { totalBooks totalUsers } users(role: \"Reader\") { studentCode } }" })
        };
        libGqlReq.Headers.Add(LibrarianAuthConstants.ApiKeyHeaderName, LibrarianAuthConstants.DefaultApiKey);
        var libGqlRes = await _client.SendAsync(libGqlReq);
        Assert.Equal(HttpStatusCode.OK, libGqlRes.StatusCode);
        using (var libDoc = JsonDocument.Parse(await libGqlRes.Content.ReadAsStringAsync()))
        {
            Assert.True(libDoc.RootElement.GetProperty("data").GetProperty("summary").GetProperty("totalBooks").GetInt32() >= 8);
            Assert.True(libDoc.RootElement.GetProperty("data").GetProperty("users").GetArrayLength() >= 5);
        }

        // 4. Empty query -> 400 BadRequest
        var emptyRes = await _client.PostAsJsonAsync("/graphql", new { query = "" });
        Assert.Equal(HttpStatusCode.BadRequest, emptyRes.StatusCode);

        // 5. Unknown field -> errors array populated
        var invalidFieldRes = await _client.PostAsJsonAsync("/graphql", new { query = "{ books { unknownField } }" });
        Assert.Equal(HttpStatusCode.OK, invalidFieldRes.StatusCode);
        var invalidRaw = await invalidFieldRes.Content.ReadAsStringAsync();
        Assert.Contains("errors", invalidRaw);
        Assert.Contains("unknownField", invalidRaw);
    }

    [Fact]
    public async Task GraphqlEndpoint_DepthLimitAndIntOverflow_ShouldReturnSafeErrors()
    {
        // Deep nesting > MaxDepth (5) -> safe GraphQL error, NOT StackOverflowException
        var deepRes = await _client.PostAsJsonAsync("/graphql", new
        {
            query = "{ a { b { c { d { e { f { g } } } } } } }"
        });
        Assert.Equal(HttpStatusCode.OK, deepRes.StatusCode);
        var deepRaw = await deepRes.Content.ReadAsStringAsync();
        Assert.Contains("Độ sâu lồng nhau", deepRaw);

        // 64-bit integer overflow -> safe GraphQL error, NOT HTTP 500
        var overflowRes = await _client.PostAsJsonAsync("/graphql", new
        {
            query = "{ reservations(limit: 999999999999999999) { id } }"
        });
        Assert.Equal(HttpStatusCode.OK, overflowRes.StatusCode);
        var overflowRaw = await overflowRes.Content.ReadAsStringAsync();
        Assert.Contains("vượt quá phạm vi 32-bit", overflowRaw);
    }

    [Fact]
    public async Task SecurityHeaders_Cors_And_CorrelationIdSanitization_ShouldBeEnforced()
    {
        // 1. Malicious X-Correlation-Id is sanitized to a fresh safe GUID
        using var req = new HttpRequestMessage(HttpMethod.Get, "/books");
        req.Headers.Add("X-Correlation-Id", "bad'\"><script>alert(1)</script>");
        req.Headers.Add("Origin", "https://evil.example");
        var res = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").First());
        Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").First());
        Assert.False(res.Headers.Contains("Access-Control-Allow-Origin")); // Untrusted origin rejected

        var echoedCorr = res.Headers.GetValues("X-Correlation-Id").First();
        Assert.DoesNotContain("<script>", echoedCorr);
        Assert.Matches("^[A-Za-z0-9\\-_]{1,64}$", echoedCorr);
    }

    [Fact]
    public async Task NullByteInQueryString_ShouldReturn400InsteadOf500()
    {
        var booksNull = await _client.GetAsync("/books?search=%00");
        Assert.Equal(HttpStatusCode.BadRequest, booksNull.StatusCode);

        var usersNull = await _client.GetAsync("/users?role=%00");
        Assert.Equal(HttpStatusCode.BadRequest, usersNull.StatusCode);
    }

    [Fact]
    public async Task OutboxRelayService_ShouldRecoverAfterMoreThanTenBrokerFailures()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var scopeFactory = _factory.Services.GetRequiredService<IServiceScopeFactory>();

        var msgId = Guid.NewGuid();
        db.OutboxMessages.Add(new Library.Data.Entities.OutboxMessage
        {
            Id = msgId,
            EventType = "ReservationCreatedEvent",
            Destination = "book-reservations",
            RoutingKey = "book-reservations",
            Payload = "{}",
            Priority = 1,
            RetryCount = 12, // Vượt ngưỡng 10 cũ nhưng vẫn phải được đẩy bù khi broker sống lại
            CorrelationId = "xunit-outbox-retry-12",
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var relay = new OutboxRelayService(
            scopeFactory,
            new FakeRabbitMqPublisher(),
            new OutboxSignal(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OutboxRelayService>.Instance);

        var processed = await relay.ProcessPendingBatchAsync();
        Assert.True(processed);

        var reloaded = await db.OutboxMessages.AsNoTracking().FirstAsync(o => o.Id == msgId);
        Assert.NotNull(reloaded.ProcessedAtUtc);
    }

    private sealed class FailingDomainEventPublisher : IRabbitMqPublisher
    {
        public Task PublishRawToQueueAsync(string queueName, string payloadJson, string? correlationId, string? messageId = null, byte priority = 1, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublishDomainEventAsync(Library.Contracts.Events.ReservationDomainEvent domainEvent, CancellationToken ct = default)
            => throw new InvalidOperationException("Simulated RabbitMQ broker outage");
    }

    [Fact]
    public async Task OutboxRelayService_ShouldNotMarkProcessedWhenDomainEventPublishFails()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var scopeFactory = _factory.Services.GetRequiredService<IServiceScopeFactory>();

        var msgId = Guid.NewGuid();
        var domainEvt = new Library.Contracts.Events.ReservationDomainEvent(
            EventId: msgId,
            EventType: "ReservationCancelled",
            RoutingKey: "reservation.cancelled",
            ReservationId: Guid.NewGuid(),
            BookId: Guid.NewGuid(),
            BookTitle: "Test Book",
            UserId: Guid.NewGuid(),
            UserName: "Test User",
            Status: Library.Contracts.Enums.ReservationStatus.Cancelled,
            RejectReason: null,
            AvailableCopies: 2,
            Actor: "Reader",
            Summary: "Cancelled during broker outage",
            CorrelationId: "xunit-outbox-domain-fail",
            OccurredAtUtc: DateTime.UtcNow,
            Priority: 1);

        db.OutboxMessages.Add(new Library.Data.Entities.OutboxMessage
        {
            Id = msgId,
            EventType = domainEvt.EventType,
            Destination = Library.Contracts.Messaging.RabbitMqTopology.DomainEventsExchange,
            RoutingKey = domainEvt.RoutingKey,
            Payload = JsonSerializer.Serialize(domainEvt, Library.Contracts.Serialization.LibraryJsonOptions.Default),
            Priority = Library.Contracts.Messaging.RabbitMqTopology.MaxPriority,
            CorrelationId = domainEvt.CorrelationId,
            CreatedAtUtc = DateTime.UtcNow.AddYears(-1)
        });
        await db.SaveChangesAsync();

        try
        {
            var relay = new OutboxRelayService(
                scopeFactory,
                new FailingDomainEventPublisher(),
                new OutboxSignal(),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<OutboxRelayService>.Instance);

            var processed = await relay.ProcessPendingBatchAsync();
            Assert.False(processed);

            var reloaded = await db.OutboxMessages.AsNoTracking().FirstAsync(o => o.Id == msgId);
            Assert.Null(reloaded.ProcessedAtUtc);
            Assert.Equal(1, reloaded.RetryCount);
            Assert.Contains("Simulated RabbitMQ broker outage", reloaded.LastError);
        }
        finally
        {
            var leftover = await db.OutboxMessages.FirstOrDefaultAsync(o => o.Id == msgId);
            if (leftover is not null)
            {
                db.OutboxMessages.Remove(leftover);
                await db.SaveChangesAsync();
            }
        }
    }
}
