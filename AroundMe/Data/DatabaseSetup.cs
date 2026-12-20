using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace AroundMe.Data;

public static class DatabaseSetup
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        var factory = services.GetRequiredService<SqlConnectionFactory>();
        if (factory.Portable) Directory.CreateDirectory("App_Data");
        var identity = services.GetRequiredService<ApplicationDbContext>();
        await identity.Database.EnsureCreatedAsync();
        await using var connection = factory.CreateConnection();
        if (!factory.Portable)
        {
            await identity.Database.ExecuteSqlRawAsync("""
                IF COL_LENGTH('dbo.AspNetUsers', 'City') IS NULL
                    ALTER TABLE dbo.AspNetUsers ADD City nvarchar(100) NULL;
                """);
            var options = new DbContextOptionsBuilder().UseSqlServer(connection).Options;
            await using var context = new DbContext(options);
            var creator = context.GetService<IRelationalDatabaseCreator>();
            if (!await creator.ExistsAsync()) await creator.CreateAsync();
        }
        var provider = factory.Portable ? "Sqlite" : "SqlServer";
        using var script = typeof(DatabaseSetup).Assembly.GetManifestResourceStream(
            $"AroundMe.Database.Setup{provider}.sql")!;
        using var reader = new StreamReader(script);
        await connection.ExecuteAsync(await reader.ReadToEndAsync());
    }
}
