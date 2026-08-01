using Microsoft.Data.SqlClient;
using SporTotoFomApp.Api.Database;

namespace SporTotoFomApp.Api.Data;

public sealed class UserAccountRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public UserAccountRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<UserAccount?> GetByIdAsync(int userId, CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken);

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            """
            SELECT TOP (1)
                u.Id,
                u.Email,
                u.DisplayName,
                u.PasswordHash,
                u.PasswordSalt,
                u.IsEmailConfirmed,
                u.IsAgeConfirmed,
                u.CreatedAt,
                COALESCE(s.Tier, 'Free') AS Tier,
                s.ValidUntil,
                s.UpdatedAt
            FROM dbo.Users u
            LEFT JOIN dbo.Subscriptions s ON s.UserId = u.Id
            WHERE u.Id = @UserId;
            """,
            connection);
        command.Parameters.AddWithValue("@UserId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? ReadUser(reader)
            : null;
    }

    public async Task<UserAccount?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken);

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            """
            SELECT TOP (1)
                u.Id,
                u.Email,
                u.DisplayName,
                u.PasswordHash,
                u.PasswordSalt,
                u.IsEmailConfirmed,
                u.IsAgeConfirmed,
                u.CreatedAt,
                COALESCE(s.Tier, 'Free') AS Tier,
                s.ValidUntil,
                s.UpdatedAt
            FROM dbo.Users u
            LEFT JOIN dbo.Subscriptions s ON s.UserId = u.Id
            WHERE u.NormalizedEmail = @NormalizedEmail;
            """,
            connection);
        command.Parameters.AddWithValue("@NormalizedEmail", NormalizeEmail(email));

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? ReadUser(reader)
            : null;
    }

    public async Task<UserAccount> CreateAsync(
        string email,
        string? displayName,
        string passwordHash,
        string passwordSalt,
        bool isAgeConfirmed,
        bool hasAcceptedTerms,
        CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken);

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            int userId;
            await using (var command = new SqlCommand(
                """
                INSERT INTO dbo.Users
                    (Email, NormalizedEmail, DisplayName, PasswordHash, PasswordSalt, IsAgeConfirmed, TermsAcceptedAt, PrivacyAcceptedAt)
                OUTPUT INSERTED.Id
                VALUES
                    (@Email, @NormalizedEmail, @DisplayName, @PasswordHash, @PasswordSalt, @IsAgeConfirmed, @TermsAcceptedAt, @PrivacyAcceptedAt);
                """,
                connection,
                transaction))
            {
                command.Parameters.AddWithValue("@Email", email.Trim());
                command.Parameters.AddWithValue("@NormalizedEmail", NormalizeEmail(email));
                command.Parameters.AddWithValue("@DisplayName", (object?)NormalizeDisplayName(displayName) ?? DBNull.Value);
                command.Parameters.AddWithValue("@PasswordHash", passwordHash);
                command.Parameters.AddWithValue("@PasswordSalt", passwordSalt);
                command.Parameters.AddWithValue("@IsAgeConfirmed", isAgeConfirmed);
                command.Parameters.AddWithValue("@TermsAcceptedAt", hasAcceptedTerms ? DateTime.UtcNow : (object)DBNull.Value);
                command.Parameters.AddWithValue("@PrivacyAcceptedAt", hasAcceptedTerms ? DateTime.UtcNow : (object)DBNull.Value);
                userId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
            }

            await UpsertSubscriptionAsync(connection, transaction, userId, "Free", null, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return await GetByIdAsync(userId, cancellationToken)
                ?? throw new InvalidOperationException("Created user could not be loaded.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<UserAccount?> SetSubscriptionTierAsync(
        int userId,
        string tier,
        CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken);

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await UpsertSubscriptionAsync(connection, null, userId, NormalizeTier(tier), null, cancellationToken);
        return await GetByIdAsync(userId, cancellationToken);
    }

    private static async Task UpsertSubscriptionAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        int userId,
        string tier,
        DateTime? validUntil,
        CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(
            """
            MERGE dbo.Subscriptions AS target
            USING (SELECT @UserId AS UserId) AS source
                ON target.UserId = source.UserId
            WHEN MATCHED THEN
                UPDATE SET
                    Tier = @Tier,
                    ValidUntil = @ValidUntil,
                    UpdatedAt = SYSDATETIME()
            WHEN NOT MATCHED THEN
                INSERT (UserId, Tier, ValidUntil)
                VALUES (@UserId, @Tier, @ValidUntil);
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@Tier", tier);
        command.Parameters.AddWithValue("@ValidUntil", (object?)validUntil ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task EnsureSchemaAsync(CancellationToken cancellationToken)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            """
            IF OBJECT_ID('dbo.Users', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Users
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
                    Email NVARCHAR(254) NOT NULL,
                    NormalizedEmail NVARCHAR(254) NOT NULL,
                    DisplayName NVARCHAR(120) NULL,
                    PasswordHash NVARCHAR(512) NOT NULL,
                    PasswordSalt NVARCHAR(256) NOT NULL,
                    IsEmailConfirmed BIT NOT NULL CONSTRAINT DF_Users_IsEmailConfirmed DEFAULT 0,
                    IsAgeConfirmed BIT NOT NULL CONSTRAINT DF_Users_IsAgeConfirmed DEFAULT 0,
                    TermsAcceptedAt DATETIME2 NULL,
                    PrivacyAcceptedAt DATETIME2 NULL,
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSDATETIME(),
                    UpdatedAt DATETIME2 NULL
                );
            END;

            IF COL_LENGTH('dbo.Users', 'TermsAcceptedAt') IS NULL
                ALTER TABLE dbo.Users ADD TermsAcceptedAt DATETIME2 NULL;

            IF COL_LENGTH('dbo.Users', 'PrivacyAcceptedAt') IS NULL
                ALTER TABLE dbo.Users ADD PrivacyAcceptedAt DATETIME2 NULL;

            IF NOT EXISTS (
                SELECT 1
                FROM sys.indexes
                WHERE name = 'UX_Users_NormalizedEmail'
                  AND object_id = OBJECT_ID('dbo.Users')
            )
                CREATE UNIQUE INDEX UX_Users_NormalizedEmail
                    ON dbo.Users (NormalizedEmail);

            IF OBJECT_ID('dbo.Subscriptions', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Subscriptions
                (
                    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Subscriptions PRIMARY KEY,
                    UserId INT NOT NULL,
                    Tier NVARCHAR(20) NOT NULL CONSTRAINT DF_Subscriptions_Tier DEFAULT 'Free',
                    ValidUntil DATETIME2 NULL,
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Subscriptions_CreatedAt DEFAULT SYSDATETIME(),
                    UpdatedAt DATETIME2 NULL,
                    CONSTRAINT FK_Subscriptions_Users FOREIGN KEY (UserId) REFERENCES dbo.Users(Id),
                    CONSTRAINT CK_Subscriptions_Tier CHECK (Tier IN ('Free', 'Premium', 'Pro'))
                );
            END;

            IF NOT EXISTS (
                SELECT 1
                FROM sys.indexes
                WHERE name = 'UX_Subscriptions_UserId'
                  AND object_id = OBJECT_ID('dbo.Subscriptions')
            )
                CREATE UNIQUE INDEX UX_Subscriptions_UserId
                    ON dbo.Subscriptions (UserId);
            """,
            connection);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static UserAccount ReadUser(SqlDataReader reader)
    {
        return new UserAccount(
            reader.GetInt32(0),
            reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.GetString(3),
            reader.GetString(4),
            reader.GetBoolean(5),
            reader.GetBoolean(6),
            reader.GetDateTime(7),
            reader.GetString(8),
            reader.IsDBNull(9) ? null : reader.GetDateTime(9),
            reader.IsDBNull(10) ? null : reader.GetDateTime(10));
    }

    public static string NormalizeTier(string tier)
    {
        return tier.Trim().ToLowerInvariant() switch
        {
            "pro" => "Pro",
            "premium" => "Premium",
            _ => "Free"
        };
    }

    private static string NormalizeEmail(string email)
    {
        return email.Trim().ToUpperInvariant();
    }

    private static string? NormalizeDisplayName(string? displayName)
    {
        return string.IsNullOrWhiteSpace(displayName)
            ? null
            : displayName.Trim()[..Math.Min(displayName.Trim().Length, 120)];
    }
}

public sealed record UserAccount(
    int Id,
    string Email,
    string? DisplayName,
    string PasswordHash,
    string PasswordSalt,
    bool IsEmailConfirmed,
    bool IsAgeConfirmed,
    DateTime CreatedAt,
    string Tier,
    DateTime? ValidUntil,
    DateTime? SubscriptionUpdatedAt);
