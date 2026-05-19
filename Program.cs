// Program.cs is the application entry point. It wires together the API endpoints,
// Redis queue, SQL repository, SignalR hub, and background worker.
using RealTimeNotificationSystem;
using RealTimeNotificationSystem.Data;
using RealTimeNotificationSystem.Hubs;
using RealTimeNotificationSystem.Notifications;
using RealTimeNotificationSystem.Redis;
using RealTimeNotificationSystem.Workers;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// Bind configuration sections from appsettings.json into strongly typed option classes.
builder.Services.Configure<QueueOptions>(builder.Configuration.GetSection("Queue"));
builder.Services.Configure<RetryOptions>(builder.Configuration.GetSection("Retry"));

// SignalR gives connected clients real-time messages over WebSockets or fallback transports.
builder.Services.AddSignalR();

// Register our storage and queue abstractions so endpoints/workers depend on interfaces.
builder.Services.AddSingleton<INotificationRepository, SqlNotificationRepository>();
builder.Services.AddSingleton<INotificationQueue, RedisNotificationQueue>();

// A single Redis connection multiplexer should be reused for the lifetime of the app.
builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var connectionString = builder.Configuration.GetConnectionString("Redis")
        ?? throw new InvalidOperationException("Missing Redis connection string.");

    var options = ConfigurationOptions.Parse(connectionString);
    // Docker services may start in different order, so do not crash forever if Redis is briefly unavailable.
    options.AbortOnConnectFail = false;

    return ConnectionMultiplexer.Connect(options);
});

// DatabaseInitializer creates the table at startup; NotificationWorker processes queued messages.
builder.Services.AddHostedService<DatabaseInitializer>();
builder.Services.AddHostedService<NotificationWorker>();

// CORS is open for learning/testing so a simple browser client can connect to SignalR.
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy
            .AllowAnyHeader()
            .AllowAnyMethod()
            .SetIsOriginAllowed(_ => true)
            .AllowCredentials();
    });
});

var app = builder.Build();

app.UseCors();
// Serves the small browser test UI from wwwroot/index.html at http://localhost:8080.
app.UseDefaultFiles();
app.UseStaticFiles();

// Health endpoint is useful for checking whether the API process is alive.
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// SignalR clients connect here and listen for the "notificationReceived" event.
app.MapHub<NotificationHub>("/hubs/notifications");

// Main API: save notification to SQL Server, push its id to Redis, then return immediately.
app.MapPost("/api/notifications", async (
    CreateNotificationRequest request,
    INotificationRepository repository,
    INotificationQueue queue,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.UserId) ||
        string.IsNullOrWhiteSpace(request.Title) ||
        string.IsNullOrWhiteSpace(request.Message))
    {
        return Results.BadRequest(new { error = "userId, title, and message are required." });
    }

    var notification = Notification.Create(
        request.UserId.Trim(),
        request.Title.Trim(),
        request.Message.Trim());

    await repository.InsertAsync(notification, cancellationToken);
    await queue.EnqueueAsync(notification.Id, cancellationToken);
    await repository.MarkQueuedAsync(notification.Id, cancellationToken);

    // 202 Accepted means the request is stored and queued, but worker delivery happens asynchronously.
    return Results.Accepted($"/api/notifications/{notification.Id}", NotificationResponse.From(notification));
});

// Helpful lookup endpoint to inspect status changes: Queued, Processing, Delivered, or Failed.
app.MapGet("/api/notifications/{id:guid}", async (
    Guid id,
    INotificationRepository repository,
    CancellationToken cancellationToken) =>
{
    var notification = await repository.GetAsync(id, cancellationToken);
    return notification is null
        ? Results.NotFound()
        : Results.Ok(NotificationResponse.From(notification));
});

app.Run();
