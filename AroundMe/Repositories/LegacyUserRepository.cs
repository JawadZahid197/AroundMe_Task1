using AroundMe.Data;
using Dapper;

namespace AroundMe.Repositories;

public class LegacyUserRepository(SqlConnectionFactory factory) : ILegacyUserRepository
{
    public async Task<int?> FindByEmailAsync(string email)
    {
        using var db = factory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<int?>(
            "SELECT UserId FROM Users WHERE Email=@Email", new { Email = email });
    }

    public async Task CreateAsync(string fullName, string username, string email, Func<int,Task> link)
    {
        var sql = """
            INSERT INTO Users (FullName, Username, Email, PasswordHash)
            OUTPUT INSERTED.UserId
            VALUES (@FullName, @Username, @Email, 'IDENTITY_MANAGED')
            """;
        if (factory.Portable) sql = sql.Replace("OUTPUT INSERTED.UserId", "") + " RETURNING UserId";
        using var db = factory.CreateConnection();
        await db.OpenAsync();
        using var tx = db.BeginTransaction();
        var id = await db.ExecuteScalarAsync<int>(sql,
            new { FullName = fullName, Username = username, Email = email }, tx);
        await link(id);
        tx.Commit();
    }
}
