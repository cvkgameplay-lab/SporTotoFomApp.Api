using Microsoft.Data.SqlClient;

namespace SporTotoFomApp.Api.Database;

public sealed class DbConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public DbConnectionFactory(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("SporTotoDb")
            ?? throw new InvalidOperationException("ConnectionStrings:SporTotoDb is not configured.");
    }

    public SqlConnection CreateConnection()
    {
        return new SqlConnection(_connectionString);
    }
}
