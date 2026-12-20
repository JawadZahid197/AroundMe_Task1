using AroundMe.Data;
using AroundMe.Models;
using Dapper;

namespace AroundMe.Repositories;

public class Repository<T> : IRepository<T> where T : class
{
    private readonly SqlConnectionFactory _factory;
    private readonly string _query;
    private readonly string _key;

    public Repository(SqlConnectionFactory factory)
    {
        _factory = factory;
        // Only fixed, trusted SQL mappings are allowed.
        if (typeof(T) == typeof(CategoryItem))
        {
            _query = "SELECT CategoryId, CategoryName FROM Categories";
            _key = "CategoryId";
        }
        else if (typeof(T) == typeof(PlaceCard))
        {
            _query = @"SELECT p.UserId, p.CategoryId, p.PlaceId, p.PlaceName, p.Description, p.Location,
                p.ImagePath, c.CategoryName, u.Username,
                (SELECT COUNT(*) FROM Likes l WHERE l.PlaceId = p.PlaceId) AS LikeCount
                FROM Places p JOIN Categories c ON p.CategoryId = c.CategoryId
                JOIN Users u ON p.UserId = u.UserId";
            _key = "p.PlaceId";
        }
        else
        {
            throw new NotSupportedException(typeof(T).Name);
        }
    }

    public async Task<List<T>> GetAllAsync()
    {
        using var connection = _factory.CreateConnection();
        var rows = await connection.QueryAsync<T>(_query);
        return rows.ToList();
    }

    public async Task<T?> GetByIdAsync(int id)
    {
        using var connection = _factory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<T>(
            _query + " WHERE " + _key + " = @Id", new { Id = id });
    }
}
