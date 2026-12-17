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

    public Task PublishRawToQueueAsync(string queueName, string payloadJson, string? correlationId, string? messageId = null, CancellationToken ct = default)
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
        Assert.DoesNotContain(users!, u => u.StudentCode.StartsWith("B22DCCN", StringComparison.OrdinalIgnoreCase));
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
        Assert.Contains("\"Pending\"", rawJson); // Verify BUG-02 fix: string enum, NOT integer 0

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
}
