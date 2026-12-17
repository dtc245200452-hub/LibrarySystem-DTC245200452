using Microsoft.AspNetCore.SignalR;

namespace Library.Api.Hubs;

public sealed class ReservationHub : Hub
{
    private readonly ILogger<ReservationHub> _logger;

    public ReservationHub(ILogger<ReservationHub> logger)
    {
        _logger = logger;
    }

    public override Task OnConnectedAsync()
    {
        _logger.LogInformation("SignalR client connected: {ConnectionId}", Context.ConnectionId);
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation("SignalR client disconnected: {ConnectionId}", Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
