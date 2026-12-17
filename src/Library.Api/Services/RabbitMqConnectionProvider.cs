using RabbitMQ.Client;

namespace Library.Api.Services;

public interface IRabbitMqConnectionProvider : IAsyncDisposable
{
    Task<IConnection> GetConnectionAsync(CancellationToken ct = default);
}

public sealed class RabbitMqConnectionProvider : IRabbitMqConnectionProvider
{
    private readonly IConfiguration _config;
    private readonly ILogger<RabbitMqConnectionProvider> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public RabbitMqConnectionProvider(IConfiguration config, ILogger<RabbitMqConnectionProvider> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task<IConnection> GetConnectionAsync(CancellationToken ct = default)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        await _lock.WaitAsync(ct);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                try { _connection.Dispose(); } catch { /* ignore stale connection */ }
                _connection = null;
            }

            var host = _config["RabbitMQ:HostName"] ?? "localhost";
            var port = int.TryParse(_config["RabbitMQ:Port"], out var p) ? p : 5672;
            var user = _config["RabbitMQ:UserName"] ?? "guest";
            var pass = _config["RabbitMQ:Password"] ?? "guest";

            var factory = new ConnectionFactory
            {
                HostName = host,
                Port = port,
                UserName = user,
                Password = pass,
                AutomaticRecoveryEnabled = true,
                TopologyRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
                RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
            };

            _logger.LogInformation("Creating RabbitMQ connection to {Host}:{Port}...", host, port);
            _connection = await factory.CreateConnectionAsync(ct);
            _logger.LogInformation("RabbitMQ connection established to {Host}:{Port}.", host, port);
            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_connection is not null)
            {
                await _connection.CloseAsync();
                _connection.Dispose();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error disposing RabbitMQ connection.");
        }
        finally
        {
            _lock.Dispose();
        }
    }
}
