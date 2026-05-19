// Domain model for one notification.
// This is the object we save in SQL Server and later send through SignalR.
namespace RealTimeNotificationSystem.Notifications;

public sealed class Notification
{
    // Unique id connects the SQL row, Redis queue item, and API response.
    public Guid Id { get; init; }
    public required string UserId { get; init; }
    public required string Title { get; init; }
    public required string Message { get; init; }

    // Status lets us track the notification lifecycle in the database.
    public required string Status { get; set; }
    public int AttemptCount { get; set; }
    public string? LastError { get; set; }

    // Timestamps help debug when the notification was created and last changed.
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }

    public static Notification Create(string userId, string title, string message)
    {
        var now = DateTimeOffset.UtcNow;

        // New notifications always start Pending; the API changes them to Queued after Redis enqueue.
        return new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = title,
            Message = message,
            Status = NotificationStatus.Pending,
            AttemptCount = 0,
            CreatedAt = now,
            UpdatedAt = now
        };
    }
}
