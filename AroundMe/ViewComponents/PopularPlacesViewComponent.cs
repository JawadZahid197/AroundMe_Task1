using AroundMe.Models;
using AroundMe.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace AroundMe.ViewComponents;

public class PopularPlacesViewComponent : ViewComponent
{
    private readonly IRepository<PlaceCard> _places;
    private readonly IMemoryCache _cache;

    public PopularPlacesViewComponent(IRepository<PlaceCard> places, IMemoryCache cache)
    {
        _places = places;
        _cache = cache;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var places = await _cache.GetOrCreateAsync("popular-places", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
            return (await _places.GetAllAsync()).OrderByDescending(p => p.LikeCount)
                .ThenByDescending(p => p.PlaceId).Take(3).ToList();
        });
        return View(places ?? new List<PlaceCard>());
    }
}
