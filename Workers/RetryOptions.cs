// Retry settings for failed SignalR delivery attempts.
// Values come from appsettings.json or Docker environment variables.
namespace RealTimeNotificationSystem.Workers;

public sealed class RetryOptions
{
    // Maximum number of attempts before the notification stays Failed.
    public int MaxAttempts { get; init; } = 3;

    // Used to calculate a small increasing delay: BaseDelaySeconds * attempt number.
    public int BaseDelaySeconds { get; init; } = 2;
}
