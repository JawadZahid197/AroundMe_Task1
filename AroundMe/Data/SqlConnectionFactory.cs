using Microsoft.Data.SqlClient;

namespace AroundMe.Data;

public class SqlConnectionFactory
{
    private readonly string _connectionString;
    private readonly bool _onAppService;

    public SqlConnectionFactory(IConfiguration configuration)
    {
        _onAppService = !string.IsNullOrWhiteSpace(configuration["WEBSITE_SITE_NAME"]);
        _connectionString = configuration.GetConnectionString("AroundMeDB")
            ?? throw new InvalidOperationException("AroundMeDB connection string is missing.");
    }

    public SqlConnection CreateConnection()
    {
        var connection = new SqlConnection(_connectionString);
        // Retry only opening the connection. Do not replay Dapper writes.
        if (_onAppService)
        {
            connection.RetryLogicProvider = SqlConfigurableRetryFactory.CreateFixedRetryProvider(
                new SqlRetryLogicOption
                {
                    NumberOfTries = 13,
                    DeltaTime = TimeSpan.FromSeconds(5),
                    TransientErrors = new[] { 40613, 40197, 40501, 10928, 10929, 49918, 49919, 49920 }
                });
        }
        return connection;
    }
}
