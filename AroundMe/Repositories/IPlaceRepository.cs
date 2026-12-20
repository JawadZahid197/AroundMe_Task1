using AroundMe.Models;
using AroundMe.ViewModels;

namespace AroundMe.Repositories;

public interface IPlaceRepository
{
    Task<List<PlaceCard>> SearchAsync(string? search, int categoryId);
    Task<int> AddAsync(int userId, PlaceCreateViewModel model, string? imagePath);
    Task<PlaceDetails?> DetailsAsync(int id, int? viewer);
    Task<List<PlaceCard>> SavedAsync(int viewer);
    Task<bool> EditAsync(int id, int userId, PlaceCreateViewModel model, string? imagePath);
    Task<bool> DeleteAsync(int id, int userId);
    Task ReactAsync(int id, int userId, bool bookmark, bool enabled);
    Task CommentAsync(int id, int userId, string body);
    Task RemoveCommentAsync(int id, int userId, int commentId);
}

