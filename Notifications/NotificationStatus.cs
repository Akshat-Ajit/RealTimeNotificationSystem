// Central list of allowed notification states.
// Constants avoid spelling mistakes like "Deliverd" in repository or worker code.
namespace RealTimeNotificationSystem.Notifications;

public static class NotificationStatus
{
    // Saved in SQL, not yet pushed to Redis.
    public const string Pending = "Pending";

    // Pushed to Redis and waiting for the worker.
    public const string Queued = "Queued";

    // Worker has picked it up and is trying to send through SignalR.
    public const string Processing = "Processing";

    // SignalR send completed successfully.
    public const string Delivered = "Delivered";

    // SignalR send failed; it may be retried depending on attempt count.
    public const string Failed = "Failed";
}
