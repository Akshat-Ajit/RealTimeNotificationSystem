# Cloud-Hosted Real-Time Notification System

A distributed real-time notification backend built with ASP.NET Core, Azure App Service, Azure SQL Database, Azure Managed Redis, SignalR, Docker, and retry handling.

This project was built locally with Docker, then deployed and verified on Azure in the Central India region. The Azure demo resources were deleted after testing to stop ongoing credit usage.

## What It Does

1. A client opens the browser test UI or calls `POST /api/notifications`.
2. The ASP.NET Core API saves the notification in SQL.
3. The API pushes the notification id into Redis.
4. A background worker reads the queued notification id.
5. The worker loads the notification from SQL.
6. The worker sends a real-time SignalR event to connected clients.
7. Delivery status is persisted back to SQL.
8. Failed delivery attempts are retried.

The architecture stays intentionally focused: no Kafka, no Kubernetes, and no unnecessary microservice split.

## Verified Azure Deployment

The project was deployed and tested with:

- **Azure App Service** hosting the ASP.NET Core API, background worker, static test UI, and SignalR hub.
- **Azure SQL Database** storing notification records and delivery status.
- **Azure Managed Redis** acting as the Redis-compatible queue backend.
- **SignalR** delivering real-time browser notifications.
- **Docker Compose** retained for local development.

Verified Central India test URL:

```text
https://rt-notifications-akshatfree.azurewebsites.net
```

The URL was tested successfully with the browser UI:

- `Signed in successfully`
- `Logged out successfully`
- Custom notification messages
- SignalR `notificationReceived` events appearing live in the page

After verification, the Azure resource group `rg-realtime-notifications` was deleted so App Service, Azure SQL, and Azure Managed Redis no longer consume Azure credit.

## Cloud Architecture

```text
Browser / API Client
  |
  | POST /api/notifications
  v
Azure App Service
  |  ASP.NET Core API
  |  Background Worker
  |  Static Test UI
  |  SignalR Hub
  |
  | 1. Persist notification
  v
Azure SQL Database
  |
  | 2. Queue notification id
  v
Azure Managed Redis
  |
  | 3. Worker dequeues id
  v
Azure App Service Worker
  |
  | 4. Send real-time event
  v
SignalR Clients
```

## Local Docker Architecture

Docker is used for local development only.

```text
Browser / API Client
  |
  v
ASP.NET Core API Container
  |
  |-- SQL Server Container
  |-- Redis Container
  `-- SignalR Hub
```

## Features

- REST endpoint for creating notifications.
- SQL persistence for notification history and delivery status.
- Redis-backed queue for asynchronous processing.
- ASP.NET Core background worker for queue consumption.
- SignalR real-time updates to connected browser clients.
- Retry handling for failed delivery attempts.
- Minimal browser UI for testing notification flow.
- Docker Compose setup for local development.
- Azure deployment and cleanup scripts.

## Tech Stack

- **ASP.NET Core 9**: Web API, hosted worker, dependency injection, SignalR.
- **Azure App Service**: Cloud hosting for the API, worker, static UI, and SignalR hub.
- **Azure SQL Database**: Cloud-hosted notification persistence.
- **Azure Managed Redis**: Cloud-hosted Redis-compatible queue backend.
- **SignalR**: Real-time browser updates.
- **Docker Compose**: Local API, SQL Server, and Redis environment.

## Project Structure

```text
.
|-- Data/
|   |-- DatabaseInitializer.cs
|   |-- INotificationRepository.cs
|   `-- SqlNotificationRepository.cs
|-- deploy/
|   `-- azure/
|       |-- deploy-azure.ps1
|       `-- cleanup-azure.ps1
|-- Hubs/
|   `-- NotificationHub.cs
|-- Notifications/
|   |-- CreateNotificationRequest.cs
|   |-- Notification.cs
|   |-- NotificationResponse.cs
|   `-- NotificationStatus.cs
|-- Redis/
|   |-- INotificationQueue.cs
|   |-- QueueOptions.cs
|   `-- RedisNotificationQueue.cs
|-- Workers/
|   |-- NotificationWorker.cs
|   `-- RetryOptions.cs
|-- wwwroot/
|   `-- index.html
|-- Program.cs
|-- appsettings.json
|-- appsettings.Production.json
|-- Dockerfile
`-- docker-compose.yml
```

## API Endpoints

### Health Check

```http
GET /health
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

### Get Notification By Id

```http
GET /api/notifications/{id}
```

Use this endpoint to inspect whether a notification is `Queued`, `Processing`, `Delivered`, or `Failed`.

## SignalR

SignalR hub URL:

```text
/hubs/notifications
```

Clients listen for:

```text
notificationReceived
```

## Browser Test UI

Local Docker:

```text
http://localhost:8080
```

Azure App Service format:

```text
https://<your-app-name>.azurewebsites.net
```

The UI sends sample notifications and listens for real-time SignalR updates.

## Local Development With Docker

Prerequisites:

- Docker Desktop
- Git

Start the local stack:

```powershell
docker compose up --build
```

Local URLs:

```text
UI:       http://localhost:8080
Health:   http://localhost:8080/health
SignalR:  http://localhost:8080/hubs/notifications
Redis:    localhost:6379
SQL:      localhost:1433
```

Stop local containers:

```powershell
docker compose down
```

## Azure Deployment

Deployment script:

```text
deploy/azure/deploy-azure.ps1
```

Cleanup script:

```text
deploy/azure/cleanup-azure.ps1
```

### Cost Warning

This exact cloud architecture can consume Azure credit because it uses Azure SQL Database and Azure Managed Redis. After testing, delete the resource group:

```powershell
.\deploy\azure\cleanup-azure.ps1
```

### Deploy

```powershell
.\deploy\azure\deploy-azure.ps1 `
  -ResourceGroup "rg-realtime-notifications" `
  -Location "centralindia" `
  -AppName "rt-notifications-api-yourname" `
  -SqlServerName "sql-rt-notifications-yourname" `
  -RedisName "redis-rt-notifications-yourname" `
  -AllowPaidResources
```

Names must be globally unique.

## Azure Configuration

Azure secrets are supplied through App Service application settings:

```text
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__SqlServer=<Azure SQL connection string>
ConnectionStrings__Redis=<Azure Managed Redis connection string>
Database__CreateDatabaseOnStartup=false
Queue__Name=notifications:queue
Retry__MaxAttempts=3
Retry__BaseDelaySeconds=2
```

The tested Azure Managed Redis connection string used this format:

```text
redis-rt-notifications-xxxx.centralindia.redis.azure.net:10000,password=<key>,ssl=True,abortConnect=False
```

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

## Resume / Portfolio Summary

**Cloud-hosted distributed real-time notification system**

- Built an ASP.NET Core notification API deployed to Azure App Service.
- Used Azure SQL Database for durable notification persistence and status tracking.
- Used Azure Managed Redis as a Redis-compatible asynchronous queue.
- Implemented SignalR real-time delivery to connected browser clients.
- Added retry handling and status transitions for reliable delivery workflow.
- Containerized the local development stack with Docker Compose.
- Added Azure deployment and cleanup scripts to control cloud credit usage.

## Future Improvements

- Add authentication and send notifications to specific users or groups.
- Add Azure Key Vault for secret management.
- Add Azure Application Insights for observability.
- Add GitHub Actions CI/CD deployment to Azure App Service.
- Add Testcontainers-based integration tests.
- Add a dead-letter queue after max retries.
- Add pagination/filtering for notification history.

## References

- [Azure App Service configuration](https://learn.microsoft.com/en-us/azure/app-service/configure-common?tabs=portal&view=vsmac-2022)
- [Azure Managed Redis documentation](https://learn.microsoft.com/en-us/azure/redis/)
- [Azure SQL connection strings with SqlClient](https://learn.microsoft.com/en-us/sql/connect/ado-net/connection-strings?view=sql-server-ver17)

## License

This project is available for learning and portfolio use. Add a license file before using it in a public or commercial setting.
