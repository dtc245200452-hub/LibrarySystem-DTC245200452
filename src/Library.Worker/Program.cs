using Library.Data;
using Library.Worker;
using Library.Worker.Services;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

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

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Host=localhost;Port=5432;Database=librarydb;Username=postgres;Password=postgres";

builder.Services.AddDbContext<LibraryDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

builder.Services.AddScoped<IReservationProcessor, ReservationProcessor>();
builder.Services.AddSingleton<WorkerEventPublisher>();
builder.Services.AddSingleton<IWorkerEventPublisher>(sp => sp.GetRequiredService<WorkerEventPublisher>());

builder.Services.AddHostedService<ReservationConsumer>();
builder.Services.AddHostedService<HoldExpirationSweeper>();
builder.Services.AddHostedService<AuditEventSubscriber>();

var host = builder.Build();
host.Run();
