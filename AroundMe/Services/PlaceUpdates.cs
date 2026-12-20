using AroundMe.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace AroundMe.Services;

public sealed class PlaceUpdates(DiscoveryCache cache, IHubContext<PlacesHub> hub,
    ILogger<PlaceUpdates> logger)
{
    public async Task PublishAsync(int? id, string kind)
    {
        if (kind != "comment") await cache.InvalidateAsync();
        try
        {
            await hub.Clients.All.SendAsync("PlaceChanged", id, kind);
        }
        catch (Exception ex)
        {
            // The database operation has already succeeded.
            logger.LogWarning(ex, "Could not deliver {Kind} notification for {Id}", kind, id);
        }
    }
}
