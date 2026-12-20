using AroundMe.Data;
using Dapper;
using Microsoft.EntityFrameworkCore;
using AroundMe.Services;

namespace AroundMe.Repositories;

public class StatsRepository : IStatsRepository
{
    private readonly SqlConnectionFactory _factory;
    private readonly ApplicationDbContext _identity;
    private readonly AccountMail _mail;

    public StatsRepository(SqlConnectionFactory factory, ApplicationDbContext identity, AccountMail mail)
    {
        _factory = factory;
        _identity = identity;
        _mail = mail;
    }

    public async Task<int> CountPlacesAsync()
    {
        using var connection = _factory.CreateConnection();
        return await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Places");
    }

    public async Task<int> CountUsersAsync()
    {
        var confirmedOnly = _mail.Enabled;
        return await _identity.Users.CountAsync(u => u.LegacyUserId != null && (!confirmedOnly || u.EmailConfirmed));
    }
}

