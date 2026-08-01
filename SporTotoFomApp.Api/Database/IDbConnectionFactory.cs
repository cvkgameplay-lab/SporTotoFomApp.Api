using Microsoft.Data.SqlClient;

namespace SporTotoFomApp.Api.Database;

public interface IDbConnectionFactory
{
    SqlConnection CreateConnection();
}
