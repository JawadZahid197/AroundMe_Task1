using AroundMe.Models;
using AroundMe.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace AroundMe.ViewComponents;

public class RecentPlacesViewComponent : ViewComponent
{
    private readonly IRepository<PlaceCard> _places;

    public RecentPlacesViewComponent(IRepository<PlaceCard> places)
    {
        _places = places;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var places = new List<PlaceCard>();
        var history = HttpContext.Session.GetString("RecentPlaces") ?? "";
        foreach (var value in history.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(value, out int id))
            {
                var place = await _places.GetByIdAsync(id);
                if (place != null) places.Add(place);
            }
        }
        return View(places);
    }
}
