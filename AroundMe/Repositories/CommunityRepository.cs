using AroundMe.Data;
using AroundMe.Models;
using Dapper;

namespace AroundMe.Repositories;

public interface ICommunityRepository
{
    Task<PlaceDetails> DetailsAsync(PlaceCard place, int? viewer);
    Task<CollectionView> CollectionAsync(int viewer);
    Task<bool> ToggleAsync(int id, int viewer, bool bookmark);
    Task<bool> CommentAsync(int id, int viewer, int? commentId, string? body);
}

public class CommunityRepository(SqlConnectionFactory factory) : ICommunityRepository
{
    public async Task<PlaceDetails> DetailsAsync(PlaceCard place, int? viewer)
    {
        using var db = factory.CreateConnection();
        using var rows = await db.QueryMultipleAsync("""
            SELECT COUNT(*) FROM Likes WHERE PlaceId=@id AND UserId=@viewer;
            SELECT COUNT(*) FROM Bookmarks WHERE PlaceId=@id AND UserId=@viewer;
            SELECT c.CommentId,c.UserId,u.Username,c.CommentText FROM Comments c
            JOIN Users u ON c.UserId=u.UserId WHERE PlaceId=@id ORDER BY CommentId DESC;
            """, new { id = place.PlaceId, viewer });
        return new(place,viewer,rows.ReadSingle<int>()>0,rows.ReadSingle<int>()>0,rows.Read<Comment>().ToList());
    }

    public async Task<CollectionView> CollectionAsync(int viewer)
    {
        using var db = factory.CreateConnection();
        const string cards = """
            SELECT p.PlaceId,p.PlaceName,p.Location,p.Description,p.ImagePath,u.Username,c.CategoryName,
            (SELECT COUNT(*) FROM Likes WHERE PlaceId=p.PlaceId) LikeCount
            FROM Places p JOIN Users u ON p.UserId=u.UserId JOIN Categories c ON p.CategoryId=c.CategoryId
            """;
        using var rows = await db.QueryMultipleAsync(cards + " WHERE p.UserId=@viewer ORDER BY p.PlaceId DESC;" +
            cards + " WHERE EXISTS (SELECT 1 FROM Bookmarks b WHERE b.PlaceId=p.PlaceId AND b.UserId=@viewer) ORDER BY p.PlaceId DESC", new {viewer});
        return new(rows.Read<PlaceCard>().ToList(),rows.Read<PlaceCard>().ToList());
    }

    public async Task<bool> ToggleAsync(int id,int viewer,bool bookmark)
    {
        // Only these two fixed identifiers can be interpolated.
        var table = bookmark ? "Bookmarks" : "Likes";
        using var db = factory.CreateConnection();
        return await db.ExecuteScalarAsync<int>($"""
            SET XACT_ABORT ON;
            BEGIN TRAN;
            IF NOT EXISTS(SELECT 1 FROM Places WITH (UPDLOCK,HOLDLOCK) WHERE PlaceId=@id)
            BEGIN ROLLBACK; SELECT 0; RETURN; END;
            DELETE FROM {table} WHERE PlaceId=@id AND UserId=@viewer;
            IF @@ROWCOUNT=0 INSERT INTO {table}(PlaceId,UserId) VALUES(@id,@viewer);
            COMMIT;
            SELECT 1;
            """,new {id,viewer}) == 1;
    }

    public async Task<bool> CommentAsync(int id,int viewer,int? commentId,string? body)
    {
        using var db = factory.CreateConnection();
        var sql = commentId == null
            ? "INSERT INTO Comments(PlaceId,UserId,CommentText) SELECT PlaceId,@viewer,@body FROM Places WITH (UPDLOCK) WHERE PlaceId=@id"
            : body == null
                ? "DELETE FROM Comments WHERE PlaceId=@id AND CommentId=@commentId AND UserId=@viewer"
                : "UPDATE Comments SET CommentText=@body WHERE PlaceId=@id AND CommentId=@commentId AND UserId=@viewer";
        return await db.ExecuteAsync(sql,new {id,viewer,commentId,body}) == 1;
    }
}
