// Runs once when the API starts. Its job is to make sure SQL Server has the
// Notifications table before the API begins handling real work.
namespace RealTimeNotificationSystem.Data;

public sealed class DatabaseInitializer(
    INotificationRepository repository,
    ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // SQL Server inside Docker can take time to boot, so startup retries keep the API resilient.
        const int maxAttempts = 12;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                logger.LogInformation("Ensuring SQL Server notification table exists.");
                await repository.EnsureCreatedAsync(cancellationToken);
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts && ex is not OperationCanceledException)
            {
                logger.LogWarning(
                    ex,
                    "SQL Server is not ready yet. Retrying database initialization ({Attempt}/{MaxAttempts}).",
                    attempt,
                    maxAttempts);

                await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
