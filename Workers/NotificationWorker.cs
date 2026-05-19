// Background worker that completes the async part of the flow:
// Redis queue -> SQL lookup -> SignalR send -> SQL status update -> retry if needed.
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using RealTimeNotificationSystem.Data;
using RealTimeNotificationSystem.Hubs;
using RealTimeNotificationSystem.Notifications;
using RealTimeNotificationSystem.Redis;

namespace RealTimeNotificationSystem.Workers;

public sealed class NotificationWorker(
    INotificationQueue queue,
    INotificationRepository repository,
    IHubContext<NotificationHub> hubContext,
    IOptions<RetryOptions> retryOptions,
    ILogger<NotificationWorker> logger) : BackgroundService
{
    private readonly RetryOptions _retryOptions = retryOptions.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Notification worker started.");

        // This loop keeps the worker alive for the lifetime of the application.
        while (!stoppingToken.IsCancellationRequested)
        {
            var notificationId = await queue.DequeueAsync(stoppingToken);
            if (notificationId is null)
            {
                // No job is available, so wait briefly instead of burning CPU.
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                continue;
            }

            await ProcessAsync(notificationId.Value, stoppingToken);
        }
    }

    private async Task ProcessAsync(Guid notificationId, CancellationToken cancellationToken)
    {
        // Redis stores only the id, so SQL Server remains the source of truth.
        var notification = await repository.GetAsync(notificationId, cancellationToken);
        if (notification is null)
        {
            logger.LogWarning("Notification {NotificationId} was queued but not found.", notificationId);
            return;
        }

        try
        {
            // Marking Processing helps you observe where a notification is in the pipeline.
            await repository.MarkProcessingAsync(notification.Id, cancellationToken);

            var response = NotificationResponse.From(notification.WithStatus(NotificationStatus.Delivered));
            // "notificationReceived" is the event name browser/mobile clients subscribe to.
            await hubContext.Clients.All.SendAsync("notificationReceived", response, cancellationToken);

            await repository.MarkDeliveredAsync(notification.Id, cancellationToken);
            logger.LogInformation("Notification {NotificationId} delivered.", notification.Id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await HandleFailureAsync(notification, ex, cancellationToken);
        }
    }

    private async Task HandleFailureAsync(
        Notification notification,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Increment attempts in SQL so retry history survives process restarts.
        var attemptCount = notification.AttemptCount + 1;
        var error = exception.Message;

        await repository.MarkFailedAsync(notification.Id, attemptCount, error, cancellationToken);

        if (attemptCount >= _retryOptions.MaxAttempts)
        {
            // After the final attempt we stop requeueing and leave the row marked Failed.
            logger.LogError(
                exception,
                "Notification {NotificationId} failed after {AttemptCount} attempts.",
                notification.Id,
                attemptCount);
            return;
        }

        // Simple backoff: each retry waits a little longer than the previous one.
        var delay = TimeSpan.FromSeconds(_retryOptions.BaseDelaySeconds * attemptCount);
        logger.LogWarning(
            exception,
            "Notification {NotificationId} failed on attempt {AttemptCount}. Retrying in {DelaySeconds}s.",
            notification.Id,
            attemptCount,
            delay.TotalSeconds);

        // Put the id back into Redis so the worker can try again later.
        await Task.Delay(delay, cancellationToken);
        await queue.EnqueueAsync(notification.Id, cancellationToken);
        await repository.MarkQueuedAsync(notification.Id, cancellationToken);
    }
}

file static class NotificationExtensions
{
    // Small helper used only in this file to shape the SignalR response status.
    public static Notification WithStatus(this Notification notification, string status)
    {
        notification.Status = status;
        notification.UpdatedAt = DateTimeOffset.UtcNow;
        return notification;
    }
}
