using Microsoft.Data.SqlClient;
using SporTotoFomApp.Api.Database;

namespace SporTotoFomApp.Api.Data;

public sealed class CouponExportRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public CouponExportRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task InsertAsync(
        string userId,
        int? roundId,
        string format,
        int couponCount,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken);

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            """
            INSERT INTO dbo.CouponExports (UserId, RoundId, Format, CouponCount, RequestHash)
            VALUES (@UserId, @RoundId, @Format, @CouponCount, @RequestHash);
            """,
            connection);

        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@RoundId", (object?)roundId ?? DBNull.Value);
        command.Parameters.AddWithValue("@Format", format);
        command.Parameters.AddWithValue("@CouponCount", couponCount);
        command.Parameters.AddWithValue("@RequestHash", requestHash);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task EnsureSchemaAsync(CancellationToken cancellationToken)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            """
            IF OBJECT_ID('dbo.CouponExports', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.CouponExports
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CouponExports PRIMARY KEY,
                    UserId NVARCHAR(200) NOT NULL,
                    RoundId INT NULL,
                    Format NVARCHAR(20) NOT NULL,
                    CouponCount INT NOT NULL,
                    RequestHash NVARCHAR(128) NOT NULL,
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_CouponExports_CreatedAt DEFAULT SYSDATETIME()
                );
            END;

            IF NOT EXISTS (
                SELECT 1
                FROM sys.indexes
                WHERE name = 'IX_CouponExports_UserId_CreatedAt'
                  AND object_id = OBJECT_ID('dbo.CouponExports')
            )
                CREATE INDEX IX_CouponExports_UserId_CreatedAt
                    ON dbo.CouponExports (UserId, CreatedAt DESC);
            """,
            connection);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
