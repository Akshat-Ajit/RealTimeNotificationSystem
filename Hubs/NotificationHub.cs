// SignalR hub for real-time notification delivery.
// Clients connect to /hubs/notifications and listen for events sent by the worker.
using Microsoft.AspNetCore.SignalR;

namespace RealTimeNotificationSystem.Hubs;

public sealed class NotificationHub : Hub
{
    // No server methods are needed yet because clients only receive messages in this project.
}
