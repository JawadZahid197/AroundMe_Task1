using AroundMe.Models;
using Microsoft.Extensions.Caching.Memory;

namespace AroundMe.Services;

public record DiscoverySnapshot(List<CategoryItem> Categories, List<PlaceCard> Places, int Members, int Total);

public sealed class DiscoveryCache(IMemoryCache cache, ILogger<DiscoveryCache> logger)
{
    private const string Key = "public-discovery";
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task<DiscoverySnapshot> ReadAsync(Func<Task<DiscoverySnapshot>> load)
    {
        await gate.WaitAsync();
        try
        {
            if (cache.TryGetValue(Key, out DiscoverySnapshot? item) && item != null)
            {
                logger.LogDebug("Discovery cache HIT");
                return item;
            }
            logger.LogDebug("Discovery cache MISS");
            return cache.Set(Key, await load(), TimeSpan.FromSeconds(60));
        }
        finally { gate.Release(); }
    }

    // Serialize removal with loads so an older read cannot refill after a write.
    public async Task InvalidateAsync()
    {
        await gate.WaitAsync();
        try { cache.Remove(Key); }
        finally { gate.Release(); }
    }
}
