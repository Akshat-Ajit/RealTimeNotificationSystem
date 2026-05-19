// Settings for the Redis queue. The value comes from appsettings.json or Docker environment variables.
namespace RealTimeNotificationSystem.Redis;

public sealed class QueueOptions
{
    // Redis list key where notification ids are stored.
    public string Name { get; init; } = "notifications:queue";
}
