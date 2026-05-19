// Response DTO returned by the API and sent to SignalR clients.
// Keeping this separate from Notification protects us from exposing internal fields later.
namespace RealTimeNotificationSystem.Notifications;

public sealed record NotificationResponse(
    Guid Id,
    string UserId,
    string Title,
    string Message,
    string Status,
    int AttemptCount,
    string? LastError,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    // Converts the database/domain model into the shape clients receive.
    public static NotificationResponse From(Notification notification) =>
        new(
            notification.Id,
            notification.UserId,
            notification.Title,
            notification.Message,
            notification.Status,
            notification.AttemptCount,
            notification.LastError,
            notification.CreatedAt,
            notification.UpdatedAt);
}
