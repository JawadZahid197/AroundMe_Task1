using Microsoft.AspNetCore.SignalR;

namespace AroundMe.Hubs;

public class NotificationHub : Hub
{
    // Notifications are sent by PlacesController after a successful insert.
}
