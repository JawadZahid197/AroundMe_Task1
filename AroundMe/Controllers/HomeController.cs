using AroundMe.Services;
using AroundMe.Models;
using AroundMe.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace AroundMe.Controllers;

public class HomeController : Controller
{
    private readonly HomeService _home;

    private readonly IRepository<PlaceCard> _places;

    public HomeController(HomeService home, IRepository<PlaceCard> places)
    {
        _home = home;
        _places = places;
    }

    public async Task<IActionResult> Details(int id, [FromServices] ICommunityRepository community,
        [FromServices] Microsoft.AspNetCore.Identity.UserManager<ApplicationUser> accounts)
    {
        var place = await _places.GetByIdAsync(id);
        if (place == null) return NotFound();

        var history = (HttpContext.Session.GetString("RecentPlaces") ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
        history.Remove(id.ToString());
        history.Insert(0, id.ToString());
        HttpContext.Session.SetString("RecentPlaces", string.Join(",", history.Take(5)));
        var viewer = User.Identity?.IsAuthenticated == true ? await accounts.GetUserAsync(User) : null;
        return View(await community.DetailsAsync(place, viewer?.LegacyUserId));
    }

    public async Task<IActionResult> Index(string? search, int categoryId = 0)
    {
        var model = await _home.GetHomeAsync(search, categoryId);
        return View(model);
    }

    // AJAX updates only the place cards; the full page stays open.
    [HttpGet]
    public async Task<IActionResult> SearchResults(string? search, int categoryId = 0)
    {
        var model = await _home.GetHomeAsync(search, categoryId);
        return PartialView("_PlaceResults", model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    public IActionResult Error()
    {
        return View();
    }
}
