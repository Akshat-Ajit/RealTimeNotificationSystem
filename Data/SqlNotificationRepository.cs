// SQL Server implementation of notification persistence.
// It uses plain ADO.NET so the data flow stays simple and visible for learning.
using Microsoft.Data.SqlClient;
using RealTimeNotificationSystem.Notifications;
using System.Data;

namespace RealTimeNotificationSystem.Data;

public sealed class SqlNotificationRepository(IConfiguration configuration) : INotificationRepository
{
    private readonly string _connectionString = configuration.GetConnectionString("SqlServer")
        ?? throw new InvalidOperationException("Missing SQL Server connection string.");
    private readonly bool _createDatabaseOnStartup = configuration.GetValue("Database:CreateDatabaseOnStartup", true);

    public async Task EnsureCreatedAsync(CancellationToken cancellationToken)
    {
        if (_createDatabaseOnStartup)
        {
            await EnsureDatabaseCreatedAsync(cancellationToken);
        }

        // For this learning project we create the table at startup instead of adding migrations.
        const string sql = """
            IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Notifications
                (
                    Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY,
                    UserId NVARCHAR(128) NOT NULL,
                    Title NVARCHAR(200) NOT NULL,
                    Message NVARCHAR(2000) NOT NULL,
                    Status NVARCHAR(32) NOT NULL,
                    AttemptCount INT NOT NULL,
                    LastError NVARCHAR(2000) NULL,
                    CreatedAt DATETIMEOFFSET NOT NULL,
                    UpdatedAt DATETIMEOFFSET NOT NULL
                );

                CREATE INDEX IX_Notifications_UserId_CreatedAt
                    ON dbo.Notifications(UserId, CreatedAt DESC);
            END
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task EnsureDatabaseCreatedAsync(CancellationToken cancellationToken)
    {
        var builder = new SqlConnectionStringBuilder(_connectionString);
        var databaseName = builder.InitialCatalog;
        builder.InitialCatalog = "master";

        const string sql = """
            IF DB_ID(@DatabaseName) IS NULL
            BEGIN
                DECLARE @Sql NVARCHAR(MAX) = N'CREATE DATABASE ' + QUOTENAME(@DatabaseName);
                EXEC sp_executesql @Sql;
            END
            """;

        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@DatabaseName", databaseName);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task InsertAsync(Notification notification, CancellationToken cancellationToken)
    {
        // Insert happens before Redis queueing so the worker can always load the notification by id.
        const string sql = """
            INSERT INTO dbo.Notifications
                (Id, UserId, Title, Message, Status, AttemptCount, LastError, CreatedAt, UpdatedAt)
            VALUES
                (@Id, @UserId, @Title, @Message, @Status, @AttemptCount, @LastError, @CreatedAt, @UpdatedAt);
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddNotificationParameters(command, notification);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<Notification?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        // Worker and debug endpoint both use this to read the current notification state.
        const string sql = """
            SELECT Id, UserId, Title, Message, Status, AttemptCount, LastError, CreatedAt, UpdatedAt
            FROM dbo.Notifications
            WHERE Id = @Id;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Id", id);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return ReadNotification(reader);
    }

    public Task MarkQueuedAsync(Guid id, CancellationToken cancellationToken) =>
        UpdateStatusAsync(id, NotificationStatus.Queued, null, null, cancellationToken);

    public Task MarkProcessingAsync(Guid id, CancellationToken cancellationToken) =>
        UpdateStatusAsync(id, NotificationStatus.Processing, null, null, cancellationToken);

    public Task MarkDeliveredAsync(Guid id, CancellationToken cancellationToken) =>
        UpdateStatusAsync(id, NotificationStatus.Delivered, null, null, cancellationToken);

    public Task MarkFailedAsync(Guid id, int attemptCount, string error, CancellationToken cancellationToken) =>
        UpdateStatusAsync(id, NotificationStatus.Failed, attemptCount, error, cancellationToken);

    private async Task UpdateStatusAsync(
        Guid id,
        string status,
        int? attemptCount,
        string? error,
        CancellationToken cancellationToken)
    {
        // All status changes go through one method to avoid repeating update SQL.
        const string sql = """
            UPDATE dbo.Notifications
            SET Status = @Status,
                AttemptCount = COALESCE(@AttemptCount, AttemptCount),
                LastError = @LastError,
                UpdatedAt = @UpdatedAt
            WHERE Id = @Id;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Id", id);
        command.Parameters.AddWithValue("@Status", status);
        command.Parameters.Add("@AttemptCount", SqlDbType.Int).Value = (object?)attemptCount ?? DBNull.Value;
        command.Parameters.AddWithValue("@LastError", (object?)error ?? DBNull.Value);
        command.Parameters.AddWithValue("@UpdatedAt", DateTimeOffset.UtcNow);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddNotificationParameters(SqlCommand command, Notification notification)
    {
        // Parameters prevent SQL injection and handle values like dates/nulls safely.
        command.Parameters.AddWithValue("@Id", notification.Id);
        command.Parameters.AddWithValue("@UserId", notification.UserId);
        command.Parameters.AddWithValue("@Title", notification.Title);
        command.Parameters.AddWithValue("@Message", notification.Message);
        command.Parameters.AddWithValue("@Status", notification.Status);
        command.Parameters.AddWithValue("@AttemptCount", notification.AttemptCount);
        command.Parameters.AddWithValue("@LastError", (object?)notification.LastError ?? DBNull.Value);
        command.Parameters.AddWithValue("@CreatedAt", notification.CreatedAt);
        command.Parameters.AddWithValue("@UpdatedAt", notification.UpdatedAt);
    }

    private static Notification ReadNotification(SqlDataReader reader) =>
        // Converts a database row back into the domain model used by the app.
        new()
        {
            Id = reader.GetGuid(0),
            UserId = reader.GetString(1),
            Title = reader.GetString(2),
            Message = reader.GetString(3),
            Status = reader.GetString(4),
            AttemptCount = reader.GetInt32(5),
            LastError = reader.IsDBNull(6) ? null : reader.GetString(6),
            CreatedAt = reader.GetFieldValue<DateTimeOffset>(7),
            UpdatedAt = reader.GetFieldValue<DateTimeOffset>(8)
        };
}
