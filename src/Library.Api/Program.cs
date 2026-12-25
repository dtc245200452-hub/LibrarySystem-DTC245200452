using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Library.Api.Auth;
using Library.Api.Endpoints;
using Library.Api.Graphql;
using Library.Api.Hubs;
using Library.Api.Middleware;
using Library.Api.Services;
using Library.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k => k.AddServerHeader = false);

// Structured Console Logging (hỗ trợ bật JSON qua biến môi trường Logging:UseJsonConsole=true)
if (builder.Configuration.GetValue<bool>("Logging:UseJsonConsole"))
{
    builder.Logging.AddJsonConsole(options =>
    {
        options.IncludeScopes = true;
        options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
        options.UseUtcTimestamp = true;
    });
}
else
{
    builder.Logging.AddSimpleConsole(options =>
    {
        options.IncludeScopes = true;
        options.SingleLine = true;
        options.TimestampFormat = "HH:mm:ss ";
    });
}

// 0. JSON Enum Serialization (Vá BUG-02: serialize enum thành chuỗi rõ ràng)
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

// 1. Swagger / OpenAPI kèm hỗ trợ JWT Bearer & X-Api-Key
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Library Reservation System API",
        Version = "v1",
        Description = "API cho Hệ thống Thư viện và Đặt mượn sách phân tán (Đề tài 20 - PTUDPT - ICTU)"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Nhập JWT Bearer token (lấy từ POST /auth/login). Ví dụ: Bearer {token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    c.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        Description = "Nhập X-Api-Key dành cho Thủ thư",
        Name = LibrarianAuthConstants.ApiKeyHeaderName,
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        },
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "ApiKey" } },
            Array.Empty<string>()
        }
    });
});

// 2. Database Connection (PostgreSQL)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Host=localhost;Port=5432;Database=librarydb;Username=postgres;Password=postgres";

builder.Services.AddDbContext<LibraryDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});
builder.Services.AddScoped<LibraryGraphqlExecutor>();

// 3. Authentication & Authorization (JWT Bearer + X-Api-Key cho Role Librarian)
var jwtSecret = builder.Configuration["Auth:JwtSecret"] ?? LibrarianAuthConstants.DefaultJwtSecret;
var jwtIssuer = builder.Configuration["Auth:JwtIssuer"] ?? "Library.Api";
var jwtAudience = builder.Configuration["Auth:JwtAudience"] ?? "Library.Clients";

builder.Services.AddSingleton<JwtTokenService>();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
        // Cho phép SignalR gửi JWT qua query string access_token trên /hubs/reservations
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/reservations"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    })
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
        LibrarianAuthConstants.ApiKeyScheme, _ => { });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(LibrarianAuthConstants.PolicyName, policy =>
    {
        policy.AddAuthenticationSchemes(
            JwtBearerDefaults.AuthenticationScheme,
            LibrarianAuthConstants.ApiKeyScheme);
        policy.RequireAuthenticatedUser();
        policy.RequireRole(LibrarianAuthConstants.LibrarianRole);
    });
});

// 4. SignalR Realtime Hub
builder.Services.AddSignalR().AddJsonProtocol(options =>
{
    options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

// 5. RabbitMQ Connection Provider, Thread-Safe Publisher & Transactional Outbox
builder.Services.AddSingleton<IRabbitMqConnectionProvider, RabbitMqConnectionProvider>();
builder.Services.AddSingleton<IRabbitMqPublisher, RabbitMqPublisher>();
builder.Services.AddSingleton<OutboxSignal>();

if (!builder.Configuration.GetValue<bool>("Testing:DisableBackgroundServices"))
{
    builder.Services.AddHostedService<OutboxRelayService>();
    builder.Services.AddHostedService<RealtimeNotificationSubscriber>();
}

// 6. Health Checks: PostgreSQL, RabbitMQ (Singleton IConnection - Vá BUG-01), OutboxBacklog
builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString, name: "PostgreSQL", tags: new[] { "db", "ready" })
    .AddRabbitMQ(
        async sp => await sp.GetRequiredService<IRabbitMqConnectionProvider>().GetConnectionAsync(),
        name: "RabbitMQ",
        tags: new[] { "mq", "ready" })
    .AddCheck<OutboxHealthCheck>("OutboxBacklog", tags: new[] { "outbox", "ready" });

// 7. CORS chặt chẽ theo danh sách Origin được phép (hỗ trợ cả REST lẫn SignalR WebSocket)
var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
var allowedOrigins = (configuredOrigins is { Length: > 0 })
    ? configuredOrigins
    : new[] { "http://localhost:5001", "https://localhost:5001", "http://127.0.0.1:5001" };

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

var app = builder.Build();

// HTTP Security Headers & Null-Byte Guard (chống MIME sniffing, Clickjacking, Referrer leakage, PostgreSQL \0 500)
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Cross-Origin-Resource-Policy"] = "cross-origin";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

    if (context.Request.Query.Any(q => q.Value.Any(v => v is not null && v.Contains('\0'))))
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { message = "Tham số truy vấn chứa ký tự null không hợp lệ." });
        return;
    }

    await next();
});

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Library API v1");
    c.RoutePrefix = "swagger";
});

app.UseCors();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

// Health check endpoint trả JSON chi tiết từng thành phần
app.MapHealthChecks("/healthz", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var result = JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
            totalDuration = $"{report.TotalDuration.TotalMilliseconds:F1} ms",
            components = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = $"{e.Value.Duration.TotalMilliseconds:F1} ms",
                data = e.Value.Data
            })
        }, new JsonSerializerOptions { WriteIndented = true });

        await context.Response.WriteAsync(result);
    }
});

// Minimal API Route Groups
app.MapGroup("/books").WithTags("Books").MapBookEndpoints();
app.MapGroup("/reservations").WithTags("Reservations").MapReservationEndpoints();
app.MapGroup("/users").WithTags("Users").MapUserEndpoints();
app.MapSystemEndpoints();
app.MapGraphqlEndpoints();

// SignalR Hub
app.MapHub<ReservationHub>("/hubs/reservations");

// Root sanity endpoint
app.MapGet("/", () => Results.Ok(new
{
    system = "Library Reservation System API",
    version = "2.1-ICTU",
    status = "Running",
    timestamp = DateTime.UtcNow,
    documentation = "/swagger",
    graphql = "/graphql",
    healthCheck = "/healthz",
    signalRHub = "/hubs/reservations"
}));

// Automatic EF Core Migration on startup with retry
if (!app.Configuration.GetValue<bool>("Testing:SkipStartupMigration"))
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

    logger.LogInformation("Verifying database connectivity and applying EF Core migrations...");
    const int maxRetries = 10;
    for (int attempt = 1; attempt <= maxRetries; attempt++)
    {
        try
        {
            await db.Database.MigrateAsync();
            logger.LogInformation("Database verified and EF Core migrations applied successfully.");
            break;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to connect/migrate database (attempt {Attempt}/{MaxRetries}). Retrying in 3s...", attempt, maxRetries);
            if (attempt == maxRetries)
            {
                logger.LogError(ex, "Could not establish database connection after multiple attempts.");
                throw;
            }
            await Task.Delay(3000);
        }
    }
}

app.Run();

public partial class Program { }
