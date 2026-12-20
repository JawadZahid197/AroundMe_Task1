using AroundMe.Data;
using AroundMe.Models;
using AroundMe.ViewModels;
using Dapper;

namespace AroundMe.Repositories;

public class PlaceRepository(SqlConnectionFactory factory) : IPlaceRepository
{
    private const string Cards = """
        SELECT p.PlaceId, p.UserId, p.CategoryId, p.PlaceName, p.Description, p.Location,
            p.ImagePath, c.CategoryName, u.Username,
            (SELECT COUNT(*) FROM Likes l WHERE l.PlaceId=p.PlaceId) AS LikeCount,
            CASE WHEN EXISTS (SELECT 1 FROM Likes l WHERE l.PlaceId=p.PlaceId AND l.UserId=@Viewer)
                THEN 1 ELSE 0 END AS Liked,
            CASE WHEN EXISTS (SELECT 1 FROM PlaceSaves s WHERE s.PlaceId=p.PlaceId AND s.UserId=@Viewer)
                THEN 1 ELSE 0 END AS Saved
        FROM Places p
        JOIN Categories c ON p.CategoryId=c.CategoryId
        JOIN Users u ON p.UserId=u.UserId

        """;

    public async Task<List<PlaceCard>> SearchAsync(string? search, int categoryId)
    {
        using var db = factory.CreateConnection();
        return (await db.QueryAsync<PlaceCard>(Cards + """
            WHERE (p.PlaceName LIKE @Pattern OR p.Description LIKE @Pattern OR p.Location LIKE @Pattern)
              AND (@CategoryId=0 OR p.CategoryId=@CategoryId)
            ORDER BY p.CreatedAt DESC, p.PlaceId DESC
            """, new { Viewer = (int?)null, Pattern = $"%{search?.Trim()}%", CategoryId = categoryId })).AsList();
    }

    public async Task<List<PlaceCard>> SavedAsync(int viewer)
    {
        using var db = factory.CreateConnection();
        return (await db.QueryAsync<PlaceCard>(Cards + """
            JOIN PlaceSaves b ON b.PlaceId=p.PlaceId AND b.UserId=@Viewer
            ORDER BY p.CreatedAt DESC, p.PlaceId DESC
            """, new { Viewer = viewer })).AsList();
    }

    public async Task<PlaceDetails?> DetailsAsync(int id, int? viewer)
    {
        using var db = factory.CreateConnection();
        var place = await db.QuerySingleOrDefaultAsync<PlaceCard>(Cards + "WHERE p.PlaceId=@Id",
            new { Id = id, Viewer = viewer });
        if (place is null) return null;
        var comments = await db.QueryAsync<PlaceComment>("""
            SELECT c.CommentId, c.UserId, c.Body, u.Username FROM PlaceComments c
            JOIN Users u ON u.UserId=c.UserId WHERE c.PlaceId=@Id ORDER BY c.CommentId
            """, new { Id = id });
        return new PlaceDetails(place, viewer, comments.AsList());
    }

    private static object Fields(int id, int userId, PlaceCreateViewModel model, string? image) => new
    {
        Id = id, UserId = userId, model.CategoryId, PlaceName = model.PlaceName.Trim(),
        Description = model.Description.Trim(), Location = model.Location.Trim(), ImagePath = image
    };

    public async Task<int> AddAsync(int userId, PlaceCreateViewModel model, string? imagePath)
    {
        using var db = factory.CreateConnection();
        var sql = """
            INSERT INTO Places (UserId,CategoryId,PlaceName,Description,Location,ImagePath)
            OUTPUT INSERTED.PlaceId
            VALUES (@UserId,@CategoryId,@PlaceName,@Description,@Location,@ImagePath)
            """;
        if (factory.Portable) sql = sql.Replace("OUTPUT INSERTED.PlaceId", "") + " RETURNING PlaceId";
        return await db.ExecuteScalarAsync<int>(sql, Fields(0, userId, model, imagePath));
    }

    public async Task<bool> EditAsync(int id, int userId, PlaceCreateViewModel model, string? imagePath)
    {
        using var db = factory.CreateConnection();
        return await db.ExecuteAsync("""
            UPDATE Places SET CategoryId=@CategoryId, PlaceName=@PlaceName, Description=@Description,
                Location=@Location, ImagePath=COALESCE(@ImagePath,ImagePath)
            WHERE PlaceId=@Id AND UserId=@UserId
            """, Fields(id, userId, model, imagePath)) == 1;
    }

    public async Task<bool> DeleteAsync(int id, int userId)
    {
        using var db = factory.CreateConnection();
        await db.OpenAsync();
        using var tx = db.BeginTransaction(System.Data.IsolationLevel.Serializable);
        var args = new { Id = id, UserId = userId };
        if (await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Places WHERE PlaceId=@Id AND UserId=@UserId", args, tx) != 1) return false;
        await db.ExecuteAsync("""
            DELETE FROM PlaceComments WHERE PlaceId=@Id;
            DELETE FROM PlaceSaves WHERE PlaceId=@Id;
            DELETE FROM Likes WHERE PlaceId=@Id;
            DELETE FROM Places WHERE PlaceId=@Id AND UserId=@UserId;
            """, args, tx);
        tx.Commit();
        return true;
    }

    public async Task ReactAsync(int id, int userId, bool bookmark, bool enabled)
    {
        var table = bookmark ? "PlaceSaves" : "Likes";
        using var db = factory.CreateConnection();
        await db.OpenAsync();
        using var tx = db.BeginTransaction(System.Data.IsolationLevel.Serializable);
        var match = $"FROM {table} WHERE PlaceId=@Id AND UserId=@UserId";
        var sql = enabled
            ? $"INSERT INTO {table} (PlaceId,UserId) SELECT @Id,@UserId WHERE NOT EXISTS (SELECT 1 {match}) AND EXISTS (SELECT 1 FROM Places WHERE PlaceId=@Id)"
            : $"DELETE {match}";
        await db.ExecuteAsync(sql, new { Id = id, UserId = userId }, tx);
        tx.Commit();
    }

    public async Task CommentAsync(int id, int userId, string body)
    {
        using var db = factory.CreateConnection();
        await db.ExecuteAsync("""
            INSERT INTO PlaceComments (PlaceId,UserId,Body)
            SELECT PlaceId,@UserId,@Body FROM Places WHERE PlaceId=@Id
            """, new { Id = id, UserId = userId, Body = body });
    }

    public async Task RemoveCommentAsync(int id, int userId, int commentId)
    {
        using var db = factory.CreateConnection();
        await db.ExecuteAsync("""
            DELETE FROM PlaceComments WHERE PlaceId=@Id AND UserId=@UserId AND CommentId=@CommentId
            """, new { Id = id, UserId = userId, CommentId = commentId });
    }
}
