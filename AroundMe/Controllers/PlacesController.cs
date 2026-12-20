using AroundMe.Services;
using AroundMe.Models;
using AroundMe.Repositories;
using AroundMe.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AroundMe.Controllers;

[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("posting")]
[Authorize, AutoValidateAntiforgeryToken]
public class PlacesController(IPlaceRepository places, ICategoryRepository categories,
    UserManager<ApplicationUser> users, PhotoStore photos,
    PlaceUpdates updates) : Controller
{
    private async Task<int?> ViewerAsync() => (await users.GetUserAsync(User))?.LegacyUserId;

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Details(int id)
    {
        var details = await places.DetailsAsync(id, await ViewerAsync());
        if (details is null) return NotFound();
        return Request.Headers["X-Requested-With"] == "XMLHttpRequest"
            ? PartialView("_Details", details) : View(details);
    }

    [HttpGet]
    public async Task<IActionResult> Saved()
    {
        if (await ViewerAsync() is not int user) return Forbid();
        return View(new HomeViewModel { Places = await places.SavedAsync(user) });
    }

    [HttpPost]
    public async Task<IActionResult> React(int id, bool bookmark, bool enabled)
    {
        if (await ViewerAsync() is not int user) return Forbid();
        await places.ReactAsync(id, user, bookmark, enabled);
        if (!bookmark) await updates.PublishAsync(id, "like");
        return MutationResult(id);
    }

    [HttpPost]
    public async Task<IActionResult> Comment(int id, string? body)
    {
        if (await ViewerAsync() is not int user) return Forbid();
        if (body?.Trim() is not { Length: > 0 and <= 500 } text)
            TempData["CommentError"] = "Write a comment between 1 and 500 characters.";
        else
        {
            await places.CommentAsync(id, user, text);
            await updates.PublishAsync(id, "comment");
        }
        return MutationResult(id);
    }

    [HttpPost]
    public async Task<IActionResult> RemoveComment(int id, int commentId)
    {
        if (await ViewerAsync() is not int user) return Forbid();
        await places.RemoveCommentAsync(id, user, commentId);
        await updates.PublishAsync(id, "comment");
        return MutationResult(id);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        if (await ViewerAsync() is not int user) return Forbid();
        var details = await places.DetailsAsync(id, user);
        if (details?.Place.UserId != user || !await places.DeleteAsync(id, user)) return NotFound();
        photos.Remove(details.Place.ImagePath);
        await updates.PublishAsync(id, "delete");
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new PlaceCreateViewModel();
        await FillCategoriesAsync(model);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        if (await ViewerAsync() is not int user) return Forbid();
        var place = (await places.DetailsAsync(id, user))?.Place;
        if (place?.UserId != user) return NotFound();
        var model = new PlaceCreateViewModel
        {
            PlaceName = place.PlaceName, Description = place.Description,
            CategoryId = place.CategoryId, Location = place.Location
        };
        await FillCategoriesAsync(model);
        return View("Create", model);
    }

    [HttpPost, RequestSizeLimit(6 * 1024 * 1024)]
    public Task<IActionResult> Create(PlaceCreateViewModel model) => SaveAsync(null, model);

    [HttpPost, RequestSizeLimit(6 * 1024 * 1024)]
    public Task<IActionResult> Edit(int id, PlaceCreateViewModel model) => SaveAsync(id, model);

    private async Task<IActionResult> SaveAsync(int? id, PlaceCreateViewModel model)
    {
        if (await ViewerAsync() is not int user) return Forbid();
        var old = id.HasValue ? (await places.DetailsAsync(id.Value, user))?.Place : null;
        if (id.HasValue && old?.UserId != user) return NotFound();
        await FillCategoriesAsync(model);
        if (!model.Categories.Any(c => c.Value == model.CategoryId?.ToString()))
            ModelState.AddModelError(nameof(model.CategoryId), "Select a valid category.");

        byte[]? photo = null;
        if (model.Photo != null)
        {
            photo = await PhotoStore.NormalizeAsync(model.Photo);
            if (photo == null)
                ModelState.AddModelError(nameof(model.Photo), "Choose a JPG, PNG or WebP up to 5 MB and 16 megapixels.");
        }
        if (!ModelState.IsValid) return View("Create", model);

        string? path = null;
        try
        {
            if (photo != null) path = await photos.SaveAsync(photo);
            if (id.HasValue)
            {
                if (!await places.EditAsync(id.Value, user, model, path))
                {
                    photos.Remove(path);
                    return NotFound();
                }
            }
            else id = await places.AddAsync(user, model, path);
        }
        catch
        {
            photos.Remove(path);
            throw;
        }
        if (path != null) photos.Remove(old?.ImagePath);
        await updates.PublishAsync(id, old == null ? "create" : "edit");
        return RedirectToAction(nameof(Details), new { id });
    }

    private IActionResult MutationResult(int id) =>
        Request.Headers["X-Requested-With"] == "XMLHttpRequest"
            ? NoContent() : RedirectToAction(nameof(Details), new { id });

    [HttpGet("/Uploads/{name}"), AllowAnonymous]
    public IActionResult Photo(string name)
    {
        if (photos.Locate(name) is not string file) return NotFound();
        var type = Path.GetExtension(name) switch
        {
            ".webp" => "image/webp",
            ".png" => "image/png",
            _ => "image/jpeg"
        };
        return PhysicalFile(file, type);
    }

    private async Task FillCategoriesAsync(PlaceCreateViewModel model)
    {
        model.Categories = (await categories.GetAllAsync())
            .Select(c => new SelectListItem(c.CategoryName, c.CategoryId.ToString())).ToList();
    }
}
