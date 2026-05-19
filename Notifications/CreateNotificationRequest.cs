// Request body for POST /api/notifications.
// It contains only the fields the client is allowed to send.
namespace RealTimeNotificationSystem.Notifications;

public sealed record CreateNotificationRequest(
    // UserId identifies who the notification belongs to.
    string UserId,

    // Title is the short notification heading.
    string Title,

    // Message is the main notification body.
    string Message);
