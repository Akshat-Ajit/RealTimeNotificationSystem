// This interface hides SQL Server details from the API and worker.
// The rest of the app only says what it needs to do with notifications.
using RealTimeNotificationSystem.Notifications;

namespace RealTimeNotificationSystem.Data;

public interface INotificationRepository
{
    // Creates the database table if it does not exist yet.
    Task EnsureCreatedAsync(CancellationToken cancellationToken);

    // Stores the original notification before it is sent to Redis.
    Task InsertAsync(Notification notification, CancellationToken cancellationToken);

    // Loads the latest notification state by id.
    Task<Notification?> GetAsync(Guid id, CancellationToken cancellationToken);

    // Status methods make the worker flow visible in SQL Server.
    Task MarkQueuedAsync(Guid id, CancellationToken cancellationToken);
    Task MarkProcessingAsync(Guid id, CancellationToken cancellationToken);
    Task MarkDeliveredAsync(Guid id, CancellationToken cancellationToken);
    Task MarkFailedAsync(Guid id, int attemptCount, string error, CancellationToken cancellationToken);
}
