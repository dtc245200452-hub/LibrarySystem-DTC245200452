using Library.Api.Auth;
using Library.Contracts.Messaging;
using Microsoft.AspNetCore.Authorization;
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

    public async Task JoinCatalogGroup()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, RabbitMqTopology.SignalRCatalogGroup);
        _logger.LogInformation("SignalR {ConnectionId} joined group '{Group}'", Context.ConnectionId, RabbitMqTopology.SignalRCatalogGroup);
    }

    public async Task JoinUserGroup(Guid userId)
    {
        if (userId == Guid.Empty) return;
        var groupName = RabbitMqTopology.GetSignalRUserGroup(userId);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        _logger.LogInformation("SignalR {ConnectionId} joined group '{Group}'", Context.ConnectionId, groupName);
    }

    public async Task LeaveUserGroup(Guid userId)
    {
        if (userId == Guid.Empty) return;
        var groupName = RabbitMqTopology.GetSignalRUserGroup(userId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
        _logger.LogInformation("SignalR {ConnectionId} left group '{Group}'", Context.ConnectionId, groupName);
    }

    [Authorize(Policy = LibrarianAuthConstants.PolicyName)]
    public async Task JoinLibrarianGroup()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, RabbitMqTopology.SignalRLibrariansGroup);
        _logger.LogInformation("SignalR {ConnectionId} joined group '{Group}'", Context.ConnectionId, RabbitMqTopology.SignalRLibrariansGroup);
    }

    public async Task LeaveLibrarianGroup()
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, RabbitMqTopology.SignalRLibrariansGroup);
        _logger.LogInformation("SignalR {ConnectionId} left group '{Group}'", Context.ConnectionId, RabbitMqTopology.SignalRLibrariansGroup);
    }
}
