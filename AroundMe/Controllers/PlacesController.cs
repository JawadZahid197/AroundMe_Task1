using AroundMe.Services;
using AroundMe.Models;
using AroundMe.Repositories;
using AroundMe.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AroundMe.Controllers;

[Authorize, AutoValidateAntiforgeryToken]
public class PlacesController(IPlaceRepository places, ICategoryRepository categories,
    UserManager<ApplicationUser> users, IWebHostEnvironment environment,
    PlaceUpdates updates, ILogger<PlacesController> logger) : Controller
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
        RemovePhoto(details.Place.ImagePath);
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

        var photo = model.Photo;
        var extension = photo is null ? null : Path.GetExtension(photo.FileName).ToLowerInvariant();
        if (photo != null && (photo.Length is < 12 or > 5242880 || !await MatchesAsync(photo, extension)))
            ModelState.AddModelError(nameof(model.Photo), "Choose a JPG, PNG or WebP image up to 5 MB.");
        if (!ModelState.IsValid) return View("Create", model);

        string? path = null;
        try
        {
            if (photo != null)
            {
                Directory.CreateDirectory(Path.Combine(environment.WebRootPath, "Uploads"));
                path = $"Uploads/{Guid.NewGuid():N}{extension}";
                await using var file = System.IO.File.Create(Path.Combine(environment.WebRootPath, path));
                await photo.CopyToAsync(file);
            }
            if (id.HasValue)
            {
                if (!await places.EditAsync(id.Value, user, model, path))
                {
                    RemovePhoto(path);
                    return NotFound();
                }
            }
            else id = await places.AddAsync(user, model, path);
        }
        catch
        {
            RemovePhoto(path);
            throw;
        }
        if (path != null) RemovePhoto(old?.ImagePath);
        await updates.PublishAsync(id, old == null ? "create" : "edit");
        return RedirectToAction(nameof(Details), new { id });
    }

    private IActionResult MutationResult(int id) =>
        Request.Headers["X-Requested-With"] == "XMLHttpRequest"
            ? NoContent() : RedirectToAction(nameof(Details), new { id });

    private static async Task<bool> MatchesAsync(IFormFile photo, string? extension)
    {
        using var stream = photo.OpenReadStream();
        var bytes = new byte[12];
        await stream.ReadExactlyAsync(bytes);
        return extension switch
        {
            ".jpg" or ".jpeg" => bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255,
            ".png" => bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".webp" => bytes.AsSpan().StartsWith("RIFF"u8) && bytes.AsSpan(8).SequenceEqual("WEBP"u8),
            _ => false
        };
    }

    private void RemovePhoto(string? path)
    {
        if (path is null || path != "Uploads/" + Path.GetFileName(path) ||
            !Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out _)) return;
        try { System.IO.File.Delete(Path.Combine(environment.WebRootPath, path)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not remove old place photo {Photo}", path);
        }
    }

    private async Task FillCategoriesAsync(PlaceCreateViewModel model)
    {
        model.Categories = (await categories.GetAllAsync())
            .Select(c => new SelectListItem(c.CategoryName, c.CategoryId.ToString())).ToList();
    }
}
