using AroundMe.Models;
using AroundMe.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using AroundMe.Repositories;
using AroundMe.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AroundMe.Controllers;

[Authorize]
public class PlacesController : Controller
{
    private readonly IRepository<PlaceCard> _cards;
    private readonly ICommunityRepository _community;
    private readonly IPlaceRepository _places;
    private readonly ICategoryRepository _categories;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IWebHostEnvironment _environment;
    private readonly IHubContext<NotificationHub> _hub;
    private readonly IMemoryCache _cache;

    public PlacesController(IPlaceRepository places, ICategoryRepository categories,
        UserManager<ApplicationUser> users, IWebHostEnvironment environment,
        IHubContext<NotificationHub> hub, IMemoryCache cache, IRepository<PlaceCard> cards, ICommunityRepository community)
    {
        _places = places;
        _categories = categories;
        _users = users;
        _environment = environment;
        _hub = hub;
        _cache = cache;
        _cards = cards;
        _community = community;
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? categoryId)
    {
        var model = new PlaceCreateViewModel();
        await FillCategoriesAsync(model);
        if (model.Categories.Any(c => c.Value == categoryId?.ToString())) model.CategoryId = categoryId;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public Task<IActionResult> Create(PlaceCreateViewModel model) => SaveAsync(model, null);

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var place = await _cards.GetByIdAsync(id);
        if (place == null || place.UserId != (await _users.GetUserAsync(User))?.LegacyUserId) return NotFound();
        var model = new PlaceCreateViewModel {
            PlaceName = place.PlaceName, CategoryId = place.CategoryId,
            Location = place.Location, Description = place.Description
        };
        await FillCategoriesAsync(model);
        ViewBag.Editing = true;
        ViewBag.CurrentPhoto = place.ImagePath;
        return View("Create", model);
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public Task<IActionResult> Edit(int id, PlaceCreateViewModel model) => SaveAsync(model, id);

    private async Task<IActionResult> SaveAsync(PlaceCreateViewModel model, int? id)
    {
        ViewBag.Editing = id.HasValue;
        await FillCategoriesAsync(model);
        var user = await _users.GetUserAsync(User);

        if (user?.LegacyUserId == null)
        {
            return StatusCode(403);
        }

        var old = id.HasValue ? await _cards.GetByIdAsync(id.Value) : null;
        if (id.HasValue && old?.UserId != user.LegacyUserId) return NotFound();
        ViewBag.CurrentPhoto = old?.ImagePath;
        if (!model.Categories.Any(c => c.Value == model.CategoryId?.ToString()))
            ModelState.AddModelError(nameof(model.CategoryId), "Select a valid category.");
        if (model.RemovePhoto && model.Photo != null)
            ModelState.AddModelError(nameof(model.Photo), "Choose either replacement or removal.");

        if (model.Photo != null && model.Photo.Length > 0)
        {
            var extension = Path.GetExtension(model.Photo.FileName).ToLowerInvariant();
            await using var input = model.Photo.OpenReadStream();
            var header = new byte[12];
            var valid = await input.ReadAtLeastAsync(header, 12, false) == 12 && (extension switch
            {
                ".jpg" or ".jpeg" => header.AsSpan().StartsWith(new byte[] {255,216,255}),
                ".png" => header.AsSpan().StartsWith(new byte[] {137,80,78,71,13,10,26,10}),
                ".webp" => header.AsSpan(0,4).SequenceEqual("RIFF"u8) && header.AsSpan(8).SequenceEqual("WEBP"u8),
                _ => false
            });
            if (!valid || model.Photo.Length > 5 * 1024 * 1024)
            {
                ModelState.AddModelError(nameof(model.Photo), "Use JPG, PNG or WEBP up to 5 MB.");
            }
        }

        if (!ModelState.IsValid)
        {
            return View("Create", model);
        }

        string? imagePath = null;
        if (model.Photo != null && model.Photo.Length > 0)
        {
            var extension = Path.GetExtension(model.Photo.FileName).ToLowerInvariant();
            var folder = Path.Combine(_environment.WebRootPath, "Uploads");
            Directory.CreateDirectory(folder);
            var fileName = Guid.NewGuid().ToString("N") + extension;
            await using var stream = System.IO.File.Create(Path.Combine(folder, fileName));
            await model.Photo.CopyToAsync(stream);
            imagePath = "Uploads/" + fileName;
        }

        try
        {
            if (old == null)
                id = await _places.AddAsync(user.LegacyUserId.Value, model, imagePath);
            else if (!await _places.UpdateAsync(old.PlaceId, user.LegacyUserId.Value, model, imagePath))
            {
                RemoveUpload(imagePath);
                return NotFound();
            }
        }
        catch
        {
            RemoveUpload(imagePath);
            throw;
        }
        if (imagePath != null || model.RemovePhoto) RemoveUpload(old?.ImagePath);
        _cache.Remove("popular-places");
        await _hub.Clients.All.SendAsync(old == null ? "PlaceAdded" : "PlaceUpdated", model.PlaceName);
        return RedirectToAction("Details", "Home", new { id });
    }

    private void RemoveUpload(string? path)
    {
        if (path == null || path != "Uploads/" + Path.GetFileName(path) ||
            !Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out _)) return;
        try { System.IO.File.Delete(Path.Combine(_environment.WebRootPath, path)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            HttpContext.RequestServices.GetRequiredService<ILogger<PlacesController>>()
                .LogWarning(e, "Unable to remove obsolete upload {Path}", path);
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var place = await _cards.GetByIdAsync(id);
        var owner = (await _users.GetUserAsync(User))?.LegacyUserId;
        if (place == null || owner == null || !await _places.DeleteAsync(id,owner.Value)) return NotFound();
        RemoveUpload(place.ImagePath);
        _cache.Remove("popular-places");
        await _hub.Clients.All.SendAsync("PlaceDeleted",place.PlaceName);
        return RedirectToAction(nameof(Mine));
    }

    [HttpGet]
    public async Task<IActionResult> Mine()
    {
        var viewer = (await _users.GetUserAsync(User))?.LegacyUserId;
        if (viewer == null) return StatusCode(403);
        return View(await _community.CollectionAsync(viewer.Value));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int id, bool bookmark)
    {
        var viewer = (await _users.GetUserAsync(User))?.LegacyUserId;
        if (viewer == null || !await _community.ToggleAsync(id, viewer.Value, bookmark)) return NotFound();
        if (!bookmark) _cache.Remove("popular-places");
        return RedirectToAction("Details", "Home", new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Comment(int id, int? commentId, string? body, bool remove)
    {
        var viewer = (await _users.GetUserAsync(User))?.LegacyUserId;
        if (!ModelState.IsValid || (remove ? commentId == null : string.IsNullOrWhiteSpace(body) || body.Length > 500))
            return BadRequest("Enter a comment of 1 to 500 characters.");
        if (viewer == null || !await _community.CommentAsync(id, viewer.Value, commentId, remove ? null : body!.Trim()))
            return NotFound();
        return RedirectToAction("Details", "Home", new { id });
    }

    private async Task FillCategoriesAsync(PlaceCreateViewModel model)
    {
        var categories = await _categories.GetAllAsync();
        model.Categories = categories.Select(category => new SelectListItem
        {
            Text = category.CategoryName,
            Value = category.CategoryId.ToString()
        }).ToList();
    }
}
