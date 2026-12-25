using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Library.Api.Auth;
using Library.Api.Services;
using Library.Contracts.DTOs;
using Library.Contracts.Enums;
using Library.Contracts.Messaging;
using Library.Contracts.Serialization;
using Library.Data;
using Library.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Xunit;

namespace Library.Tests;

public class ComprehensiveEdgeCaseAndAuthZTests : IClassFixture<LibraryApiTestFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly LibraryApiTestFactory _factory;
    private readonly HttpClient _client;

    public ComprehensiveEdgeCaseAndAuthZTests(LibraryApiTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> GetLibrarianJwtAsync()
    {
        var resp = await _client.PostAsJsonAsync("/auth/login", new LoginRequest(LibrarianAuthConstants.DefaultUsername, LibrarianAuthConstants.DefaultPassword));
        resp.EnsureSuccessStatusCode();
        var data = await resp.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
        return data!.AccessToken;
    }

    // ==================== LOW / EDGE-CASE TESTS ====================

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("normal-value", "normal-value")]
    [InlineData("line1\r\nline2\nline3\r", "line1line2line3")]
    [InlineData("Tiếng Việt có dấu", "Tiếng Việt có dấu")]
    public void LogSanitizer_Clean_ShouldStripCrLfAndPreserveValidText(string? input, string expected)
    {
        Assert.Equal(expected, LogSanitizer.Clean(input));
    }

    [Fact]
    public void LogSanitizer_Clean_ShouldTruncateToMaxLength()
    {
        var longText = new string('A', 200);
        var cleaned = LogSanitizer.Clean(longText, maxLength: 64);
        Assert.Equal(64, cleaned.Length);
    }

    [Fact]
    public void RabbitMqTopology_Helpers_ShouldReturnExpectedValues()
    {
        var args = RabbitMqTopology.CreateWorkQueueArguments("book-reservations");
        Assert.Equal(RabbitMqTopology.DeadLetterExchange, args["x-dead-letter-exchange"]);
        Assert.Equal("book-reservations.dlq", args["x-dead-letter-routing-key"]);
        Assert.Equal((int)RabbitMqTopology.MaxPriority, args["x-max-priority"]);

        var userId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        Assert.Equal("user:11111111-1111-1111-1111-111111111111", RabbitMqTopology.GetSignalRUserGroup(userId));
    }

    [Fact]
    public async Task BookEndpoints_SearchFilterCategoriesAndDetail_ShouldHandleEdgeCases()
    {
        // Search by title (case-insensitive)
        var searchRes = await _client.GetAsync("/books?search=pragmatic");
        Assert.Equal(HttpStatusCode.OK, searchRes.StatusCode);
        var searchBooks = await searchRes.Content.ReadFromJsonAsync<List<BookListDto>>(JsonOptions);
        Assert.NotNull(searchBooks);
        Assert.Contains(searchBooks!, b => b.Title.Contains("Pragmatic", StringComparison.OrdinalIgnoreCase));

        // Search by category
        var catRes = await _client.GetAsync("/books?category=Database");
        Assert.Equal(HttpStatusCode.OK, catRes.StatusCode);
        var catBooks = await catRes.Content.ReadFromJsonAsync<List<BookListDto>>(JsonOptions);
        Assert.NotNull(catBooks);
        Assert.All(catBooks!, b => Assert.Equal("Database", b.Category));

        // Search with special characters / no match returns empty 200
        var emptyRes = await _client.GetAsync("/books?search=%25_no_match_xyz_999");
        Assert.Equal(HttpStatusCode.OK, emptyRes.StatusCode);
        var emptyBooks = await emptyRes.Content.ReadFromJsonAsync<List<BookListDto>>(JsonOptions);
        Assert.Empty(emptyBooks!);

        // Categories endpoint
        var categoriesRes = await _client.GetAsync("/books/categories");
        Assert.Equal(HttpStatusCode.OK, categoriesRes.StatusCode);
        var categories = await categoriesRes.Content.ReadFromJsonAsync<List<string>>(JsonOptions);
        Assert.NotNull(categories);
        Assert.True(categories!.Count >= 3);

        // Book detail 200 & 404
        var detailOk = await _client.GetAsync($"/books/{LibraryDbContext.SeedBook1Id}");
        Assert.Equal(HttpStatusCode.OK, detailOk.StatusCode);
        var detailNotFound = await _client.GetAsync($"/books/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, detailNotFound.StatusCode);
    }

    [Fact]
    public async Task BookEndpoints_CreateBook_ValidationDuplicateIsbnAndSuccess()
    {
        var token = await GetLibrarianJwtAsync();
        using var authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Empty title -> 400
        var badTitle = await authed.PostAsJsonAsync("/books", new CreateBookRequest("", "Author", null, "Tech", null, 2025, 2));
        Assert.Equal(HttpStatusCode.BadRequest, badTitle.StatusCode);

        // TotalCopies < 1 -> 400
        var badCopies = await authed.PostAsJsonAsync("/books", new CreateBookRequest("Valid Title", "Author", null, "Tech", null, 2025, 0));
        Assert.Equal(HttpStatusCode.BadRequest, badCopies.StatusCode);

        // Happy path -> 201 (with fallback category & year)
        var uniqueIsbn = $"978-604-{System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 999999)}";
        var created = await authed.PostAsJsonAsync("/books", new CreateBookRequest("Distributed Test Book", "ICTU Author", uniqueIsbn, "", "Desc", 1800, 3));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var dto = await created.Content.ReadFromJsonAsync<BookDetailDto>(JsonOptions);
        Assert.Equal("General", dto!.Category);
        Assert.True(dto.PublishYear >= 2025);

        // Duplicate ISBN -> 409 Conflict
        var dup = await authed.PostAsJsonAsync("/books", new CreateBookRequest("Another Title", "Author", uniqueIsbn, "Tech", null, 2025, 2));
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    // ==================== MEDIUM / AUTHZ / NEGATIVE MATRIX ====================

    [Theory]
    [InlineData("GET", "/stats")]
    [InlineData("GET", "/audit-logs")]
    [InlineData("POST", "/books")]
    [InlineData("PUT", "/reservations/00000000-0000-0000-0000-000000000001/borrow")]
    [InlineData("PUT", "/reservations/00000000-0000-0000-0000-000000000001/return")]
    public async Task AuthZ_ProtectedEndpoints_WithoutCredentials_ShouldReturn401(string method, string path)
    {
        using var req = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT")
        {
            req.Content = JsonContent.Create(new { });
        }

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task AuthLogin_InvalidPasswordAndTamperedJwt_ShouldReturn401()
    {
        var badLogin = await _client.PostAsJsonAsync("/auth/login", new LoginRequest("librarian", "WrongPassword!"));
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);

        using var badJwtClient = _factory.CreateClient();
        badJwtClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJmYWtlIn0.invalid_sig");
        var statsRes = await badJwtClient.GetAsync("/stats");
        Assert.Equal(HttpStatusCode.Unauthorized, statsRes.StatusCode);

        using var badKeyClient = _factory.CreateClient();
        badKeyClient.DefaultRequestHeaders.Add(LibrarianAuthConstants.ApiKeyHeaderName, "wrong-api-key");
        var auditRes = await badKeyClient.GetAsync("/audit-logs");
        Assert.Equal(HttpStatusCode.Unauthorized, auditRes.StatusCode);
    }

    [Fact]
    public async Task ReservationEndpoints_NotFoundAndInvalidStateTransitions_ShouldReturn404Or409()
    {
        var token = await GetLibrarianJwtAsync();
        using var authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var missingId = Guid.NewGuid();

        // GET /reservations/{id} -> 404
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/reservations/{missingId}")).StatusCode);

        // POST /reservations with non-existent book/user -> 404
        var badBook = await _client.PostAsJsonAsync("/reservations", new CreateReservationRequest(missingId, LibraryDbContext.SeedUser1Id));
        Assert.Equal(HttpStatusCode.NotFound, badBook.StatusCode);
        var badUser = await _client.PostAsJsonAsync("/reservations", new CreateReservationRequest(LibraryDbContext.SeedBook1Id, missingId));
        Assert.Equal(HttpStatusCode.NotFound, badUser.StatusCode);

        // PUT cancel / borrow / return on non-existent reservation -> 404
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsync($"/reservations/{missingId}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await authed.PutAsync($"/reservations/{missingId}/borrow", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await authed.PutAsync($"/reservations/{missingId}/return", null)).StatusCode);

        // GET /reservations?status=Pending & /users/{id}/reservations?onlyActive=true/false
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/reservations?status=Pending")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/users/{LibraryDbContext.SeedUser1Id}/reservations?onlyActive=true")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/users/{LibraryDbContext.SeedUser1Id}/reservations?onlyActive=false")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await authed.GetAsync("/audit-logs?take=10")).StatusCode);
    }

    [Fact]
    public async Task GraphqlEndpoint_AllResolversAndErrors_ShouldWork()
    {
        var token = await GetLibrarianJwtAsync();
        using var authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Query single book + users + reservations + summary (as librarian)
        var gql = new
        {
            query = $@"{{
                book(id: ""{LibraryDbContext.SeedBook1Id}"") {{ id title author availableCopies }}
                users {{ id fullName role }}
                reservations(limit: 5) {{ id status priority book {{ title }} user {{ fullName }} }}
                summary {{ totalBooks totalCopies availableCopies }}
            }}"
        };
        var res = await authed.PostAsJsonAsync("/graphql", gql);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.Contains("\"book\"", body);
        Assert.Contains("\"users\"", body);
        Assert.Contains("\"summary\"", body);

        // Malformed GraphQL syntax returns 200 OK with errors array per GraphQL over HTTP spec (no 500)
        var badRes = await _client.PostAsJsonAsync("/graphql", new { query = "{ books { id" });
        Assert.Equal(HttpStatusCode.OK, badRes.StatusCode);
        Assert.Contains("\"errors\"", await badRes.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OutboxHealthCheck_ShouldReturnHealthyAndDegradedBasedOnPendingAge()
    {
        var scopeFactory = _factory.Services.GetRequiredService<IServiceScopeFactory>();
        var healthCheck = new OutboxHealthCheck(scopeFactory);
        var ctx = new HealthCheckContext();

        // Clean any pending outbox messages first
        using (var scope = scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            var pending = await db.OutboxMessages.Where(m => m.ProcessedAtUtc == null).ToListAsync();
            foreach (var m in pending) m.ProcessedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        var healthy = await healthCheck.CheckHealthAsync(ctx);
        Assert.Equal(HealthStatus.Healthy, healthy.Status);

        // Insert a stale pending outbox message (> 30s old) -> Degraded
        var staleId = Guid.NewGuid();
        using (var scope = scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = staleId,
                EventType = "ReservationRequested",
                Destination = "book-reservations",
                RoutingKey = "book-reservations",
                Payload = "{}",
                CorrelationId = "hc-stale-1",
                CreatedAtUtc = DateTime.UtcNow.AddSeconds(-60),
                RetryCount = 0
            });
            await db.SaveChangesAsync();
        }

        var degraded = await healthCheck.CheckHealthAsync(ctx);
        Assert.Equal(HealthStatus.Degraded, degraded.Status);

        // Clean up so other tests see clean state
        using (var scope = scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            var stale = await db.OutboxMessages.FirstAsync(m => m.Id == staleId);
            stale.ProcessedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task ReservationEndpoints_DetailCancelRestoreBorrowReturnConflictsAndAuditLogs_ShouldWork()
    {
        var token = await GetLibrarianJwtAsync();
        using var authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var scopeFactory = _factory.Services.GetRequiredService<IServiceScopeFactory>();
        var resPendingId = Guid.NewGuid();
        var resReservedId = Guid.NewGuid();
        int beforeCopies;

        using (var scope = scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            var book = await db.Books.FirstAsync(b => b.Id == LibraryDbContext.SeedBook4Id);
            book.AvailableCopies = Math.Max(0, book.TotalCopies - 1);
            beforeCopies = book.AvailableCopies;

            db.Reservations.Add(new Reservation
            {
                Id = resPendingId,
                BookId = LibraryDbContext.SeedBook5Id,
                UserId = LibraryDbContext.SeedUser4Id,
                Status = ReservationStatus.Pending,
                Priority = 1,
                CorrelationId = "edge-pending-1"
            });
            db.Reservations.Add(new Reservation
            {
                Id = resReservedId,
                BookId = book.Id,
                UserId = LibraryDbContext.SeedUser3Id,
                Status = ReservationStatus.Reserved,
                Priority = 2,
                CorrelationId = "edge-reserved-1",
                ExpiresAt = DateTime.UtcNow.AddHours(24)
            });
            db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                EventId = Guid.NewGuid(),
                EventType = "ReservationCreated",
                RoutingKey = "reservation.created",
                ReservationId = resPendingId,
                BookId = LibraryDbContext.SeedBook5Id,
                UserId = LibraryDbContext.SeedUser4Id,
                Actor = "TestSuite",
                Summary = "Seeded audit log for DTO coverage",
                CorrelationId = "edge-audit-1",
                OccurredAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        // GET /reservations/{id} -> 200 OK
        var detailRes = await _client.GetAsync($"/reservations/{resPendingId}");
        Assert.Equal(HttpStatusCode.OK, detailRes.StatusCode);

        // GET /reservations?userId=... and GET /users?role=Reader
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/reservations?userId={LibraryDbContext.SeedUser4Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/users?role=Reader")).StatusCode);

        // Invalid state transitions -> 400 BadRequest
        Assert.Equal(HttpStatusCode.BadRequest, (await authed.PutAsync($"/reservations/{resPendingId}/borrow", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await authed.PutAsync($"/reservations/{resReservedId}/return", null)).StatusCode);

        // Cancel Reserved -> 200 OK and restores copy; cancelling again -> 400 BadRequest
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsync($"/reservations/{resReservedId}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsync($"/reservations/{resReservedId}/cancel", null)).StatusCode);

        using (var scope = scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
            var book = await db.Books.AsNoTracking().FirstAsync(b => b.Id == LibraryDbContext.SeedBook4Id);
            Assert.Equal(beforeCopies + 1, book.AvailableCopies);
        }

        // Audit logs DTO serialization
        var logsRes = await authed.GetAsync("/audit-logs?take=5");
        Assert.Equal(HttpStatusCode.OK, logsRes.StatusCode);
        var logs = await logsRes.Content.ReadFromJsonAsync<List<AuditLogDto>>(JsonOptions);
        Assert.NotEmpty(logs!);
    }

    [Fact]
    public async Task GraphqlEndpoint_FiltersCommentsAndInvalidArguments_ShouldHandleGracefully()
    {
        var token = await GetLibrarianJwtAsync();
        using var authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var filterGql = new
        {
            query = @"# Comment line
                query FilterQuery {
                    books(search: ""Clean"", category: ""Software Engineering"", limit: 2) {
                        id title author isbn category publishYear totalCopies availableCopies
                    }
                    users(role: ""Reader"") { id fullName email role }
                    reservations(status: ""Pending"", limit: 2) { id status priority }
                }"
        };
        var okRes = await authed.PostAsJsonAsync("/graphql", filterGql);
        Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);
        var okBody = await okRes.Content.ReadAsStringAsync();
        Assert.Contains("Clean Architecture", okBody);

        // Invalid book id & unknown root field -> safe GraphQL errors (no 500)
        var errRes = await _client.PostAsJsonAsync("/graphql", new { query = "{ book(id: \"not-a-guid\") { id } unknownRoot { id } }" });
        Assert.Equal(HttpStatusCode.OK, errRes.StatusCode);
        Assert.Contains("\"errors\"", await errRes.Content.ReadAsStringAsync());
    }
}
