using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

namespace AroundMe.Data;

public sealed class SqlConnectionFactory(IConfiguration config)
{
    public bool Portable { get; } = config.GetValue<bool>("UseSqlite");

    public DbConnection CreateConnection() => Portable
        ? new SqliteConnection("Data Source=App_Data/places.db;Foreign Keys=True")
        : new SqlConnection(config.GetConnectionString("AroundMeDB")
            ?? throw new InvalidOperationException("Missing AroundMeDB connection string."));
}
