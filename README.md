# Real Time Notification System

A focused backend project that demonstrates a real-time notification pipeline using ASP.NET Core, SQL Server, Redis, SignalR, Docker, and retry handling.

The goal is intentionally simple:

1. A client calls `POST /api/notifications`.
2. The notification is saved in SQL Server.
3. The notification id is pushed into a Redis queue.
4. A background worker reads from Redis.
5. The worker sends the notification to connected SignalR clients.
6. Delivery status is persisted back to SQL Server.
7. Failed delivery attempts are retried.

No Kafka, Kubernetes, microservice sprawl, or complex frontend. This project is a clean backend implementation of one complete notification flow.

## Features

- Create notifications through a REST API.
- Persist notifications in SQL Server.
- Queue notification jobs in Redis.
- Process queued jobs with an ASP.NET Core background worker.
- Send real-time messages through SignalR.
- Track notification status: `Pending`, `Queued`, `Processing`, `Delivered`, `Failed`.
- Retry failed delivery attempts with a small increasing delay.
- Run the full stack with Docker Compose.

## Tech Stack

- **ASP.NET Core 9**: Web API, dependency injection, hosted worker, SignalR.
- **SQL Server**: Durable notification storage and status tracking.
- **Redis**: Lightweight queue for notification job ids.
- **SignalR**: Real-time delivery to connected clients.
- **Docker Compose**: Local API, Redis, and SQL Server environment.

## Architecture Flow

```text
Client
  |
  | POST /api/notifications
  v
ASP.NET Core API
  |
  | 1. Save notification
  v
SQL Server
  |
  | 2. Push notification id
  v
Redis Queue
  |
  | 3. Worker dequeues id
  v
Background Worker
  |
  | 4. Load notification from SQL Server
  | 5. Send real-time event
  v
SignalR Hub
  |
  v
Connected Clients
```

## Project Structure

```text
.
|-- Data/
|   |-- DatabaseInitializer.cs        # Creates the Notifications table at startup
|   |-- INotificationRepository.cs    # Persistence contract used by API and worker
|   `-- SqlNotificationRepository.cs  # SQL Server implementation
|-- Hubs/
|   `-- NotificationHub.cs            # SignalR hub clients connect to
|-- Notifications/
|   |-- CreateNotificationRequest.cs  # Request body for creating notifications
|   |-- Notification.cs               # Domain model saved in SQL Server
|   |-- NotificationResponse.cs       # API and SignalR response shape
|   `-- NotificationStatus.cs         # Central notification status constants
|-- Redis/
|   |-- INotificationQueue.cs         # Queue contract
|   |-- QueueOptions.cs               # Redis queue settings
|   `-- RedisNotificationQueue.cs     # Redis list-based queue implementation
|-- Workers/
|   |-- NotificationWorker.cs         # Reads queue, sends SignalR, updates status, retries
|   `-- RetryOptions.cs               # Retry configuration
|-- Program.cs                        # App startup, DI, endpoints, SignalR route
|-- appsettings.json                  # Local configuration
|-- Dockerfile                        # API container build
`-- docker-compose.yml                # API + Redis + SQL Server
```

## API Endpoints

### Health Check

```http
GET /health
```

Response:

```json
{
  "status": "ok"
}
```

### Create Notification

```http
POST /api/notifications
Content-Type: application/json
```

Request body:

```json
{
  "userId": "user-1",
  "title": "Hello",
  "message": "This is a real-time notification."
}
```

Successful response: `202 Accepted`

```json
{
  "id": "notification-guid",
  "userId": "user-1",
  "title": "Hello",
  "message": "This is a real-time notification.",
  "status": "Pending",
  "attemptCount": 0,
  "lastError": null,
  "createdAt": "2026-05-19T00:00:00+00:00",
  "updatedAt": "2026-05-19T00:00:00+00:00"
}
```

### Get Notification By Id

```http
GET /api/notifications/{id}
```

Use this endpoint to inspect whether a notification is `Queued`, `Processing`, `Delivered`, or `Failed`.

## SignalR

SignalR hub URL:

```text
http://localhost:8080/hubs/notifications
```

Clients should listen for this event:

```text
notificationReceived
```

The event payload uses the same shape as `NotificationResponse`.

## Browser Test UI

The project includes a small static test UI at:

```text
http://localhost:8080
```

Use it to send sample notifications such as:

- `You signed in successfully.`
- `You logged out successfully.`
- Custom messages typed in the browser

The page connects to SignalR and shows incoming `notificationReceived` events in real time.

## Running With Docker

Prerequisites:

- Docker Desktop
- Git

After installing Docker Desktop on Windows, restart your terminal so the `docker`
command is available from PowerShell or Command Prompt.

If `docker` is still not recognized, add this folder to your Windows `Path`
environment variable:

```text
C:\Program Files\Docker\Docker\resources\bin
```

To add it manually:

1. Open **Start** and search for **Environment Variables**.
2. Open **Edit the system environment variables**.
3. Click **Environment Variables**.
4. Under your user variables, select **Path**.
5. Click **Edit**.
6. Add:

```text
C:\Program Files\Docker\Docker\resources\bin
```

7. Save everything and restart your terminal.

Verify Docker:

```powershell
docker --version
docker compose version
docker info
```

Start the full stack:

```powershell
docker compose up --build
```

The API will be available at:

```text
http://localhost:8080
```

Open that URL in your browser to use the notification test UI.

Redis will be available at:

```text
localhost:6379
```

SQL Server will be available at:

```text
localhost:1433
```

Default SQL Server credentials from `docker-compose.yml`:

```text
User Id: sa
Password: Your_strong_password123
Database: NotificationsDb
```

On the first run, SQL Server can take a little time to become ready. The API
includes startup retry logic and creates the `NotificationsDb` database/table
automatically.

Useful Docker commands:

```powershell
docker compose ps
docker compose logs -f api
docker compose down
docker compose up --build -d
```

## Testing The API

PowerShell:

```powershell
Invoke-RestMethod `
  -Method Post `
  -Uri http://localhost:8080/api/notifications `
  -ContentType "application/json" `
  -Body '{"userId":"user-1","title":"Hello","message":"This is real time."}'
```

curl:

```bash
curl -X POST http://localhost:8080/api/notifications \
  -H "Content-Type: application/json" \
  -d '{"userId":"user-1","title":"Hello","message":"This is real time."}'
```

Health check:

```bash
curl http://localhost:8080/health
```

## Configuration

Local settings are stored in `appsettings.json`.

Important values:

```json
{
  "ConnectionStrings": {
    "SqlServer": "Server=localhost,1433;Database=NotificationsDb;User Id=sa;Password=Your_strong_password123;TrustServerCertificate=True",
    "Redis": "localhost:6379"
  },
  "Queue": {
    "Name": "notifications:queue"
  },
  "Retry": {
    "MaxAttempts": 3,
    "BaseDelaySeconds": 2
  }
}
```

When running through Docker Compose, these values are overridden by environment variables so the API can connect to the `redis` and `sqlserver` containers.

## Notification Status Lifecycle

```text
Pending
  -> Queued
  -> Processing
  -> Delivered
```

If delivery fails:

```text
Processing
  -> Failed
  -> Queued
  -> Processing
```

After the maximum retry count is reached, the notification remains `Failed`.

## What This Project Intentionally Avoids

- Kafka
- Kubernetes
- Multiple microservices
- Complex frontend
- Authentication/authorization
- Production-grade observability
- Distributed tracing

Those can be added later, but this repository focuses on the core backend notification pipeline first.

## Future Improvements

- Add authentication and send notifications to specific users/groups.
- Add integration tests with Testcontainers.
- Add a small sample SignalR client.
- Add dead-letter queue support after max retries.
- Add pagination/filtering for notification history.
- Move SQL schema creation to migrations for a larger production project.

## License

This project is available for learning and portfolio use. Add a license file before using it in a public or commercial setting.
