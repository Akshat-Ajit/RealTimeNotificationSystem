// Redis-backed queue implementation.
// It stores only notification ids; the full notification stays in SQL Server.
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace RealTimeNotificationSystem.Redis;

public sealed class RedisNotificationQueue(
    IConnectionMultiplexer redis,
    IOptions<QueueOptions> options) : INotificationQueue
{
    private readonly IDatabase _database = redis.GetDatabase();
    private readonly string _queueName = options.Value.Name;

    public async Task EnqueueAsync(Guid notificationId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Right push adds new jobs to the end of the Redis list.
        await _database.ListRightPushAsync(_queueName, notificationId.ToString("D"));
    }

    public async Task<Guid?> DequeueAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Left pop removes the oldest queued job, giving us simple FIFO processing.
        var value = await _database.ListLeftPopAsync(_queueName);
        if (value.IsNullOrEmpty)
        {
            return null;
        }

        // If a bad value somehow gets into Redis, ignore it instead of crashing the worker.
        return Guid.TryParse(value!, out var notificationId)
            ? notificationId
            : null;
    }
}
