// Queue abstraction used by the API and worker.
// Today Redis implements it, but the rest of the app does not need Redis-specific code.
namespace RealTimeNotificationSystem.Redis;

public interface INotificationQueue
{
    // API calls this after saving the notification in SQL Server.
    Task EnqueueAsync(Guid notificationId, CancellationToken cancellationToken);

    // Worker calls this to get the next notification id to process.
    Task<Guid?> DequeueAsync(CancellationToken cancellationToken);
}
