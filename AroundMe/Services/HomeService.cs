using AroundMe.Repositories;
using AroundMe.ViewModels;

namespace AroundMe.Services;

public class HomeService(IPlaceRepository places, ICategoryRepository categories,
    IStatsRepository stats, DiscoveryCache cache)
{
    public async Task<HomeViewModel> GetHomeAsync(string? search, int categoryId)
    {
        var data = await cache.ReadAsync(async () => new DiscoverySnapshot(
            await categories.GetAllAsync(), await places.SearchAsync(null, 0),
            await stats.CountUsersAsync(), await stats.CountPlacesAsync()));

        // Arbitrary search strings and personalized pages never create cache keys.
        return new HomeViewModel
        {
            Search = search,
            CategoryId = categoryId,
            Places = categoryId == 0 && string.IsNullOrWhiteSpace(search)
                ? data.Places : await places.SearchAsync(search, categoryId),
            Categories = data.Categories,
            TotalPlaces = data.Total,
            TotalUsers = data.Members
        };
    }
}
