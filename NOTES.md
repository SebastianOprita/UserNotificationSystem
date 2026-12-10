# User Notification System

A .NET 10 Azure Functions application that reads users changed since the last processed SQL Server `rowversion`, creates notification messages for eligible users, and publishes them to the Azure Service Bus `notifications` queue.

## Prerequisites

- .NET 10 SDK or later
- Docker Desktop running to launch the local Aspire dependencies (Azure Storage and Service Bus emulators, plus SQL Server)

## Build and test

Run these commands from the repository root:

```powershell
dotnet restore
dotnet build
dotnet test
```

The solution uses Microsoft.Testing.Platform for `dotnet test`, configured in [`global.json`](global.json). The automated tests are unit tests. They cover configuration validation, activity behavior, paging and notification filtering, orchestration fan-out/retries/checkpointing, and failure logging.

## Run locally

Start the Aspire AppHost from the repository root:

```powershell
dotnet run --project .\Aspire\UserNotificationSystem.AppHost\UserNotificationSystem.AppHost.csproj
```

The AppHost starts Azure Storage and Service Bus emulators and a SQL Server database, then supplies their connection settings to the Functions project. Open the Aspire dashboard shown in the console to inspect the resources and application logs.

At startup, the Infrastructure project applies the embedded schema and stored procedure scripts. In the Development environment it also runs `SeedDevelopment.sql`, which inserts sample users. The timer starts a notification orchestration every 15 minutes; the schedule is currently defined in `NotificationTimerFunction`.

## Processing in batches

Orchestrator split the work in batches that run in parallel.

Each batch covers a rowversion interval. The activity reads pages until there are no records or SQL returns no new continuation rowversion. It sends a message only for users whose `NotificationFlag` is true. The orchestrator advances the checkpoint only after all batch activities succeed. If a batch exhausts its configured retries, the run is logged as failed and the checkpoint is not advanced.

## Components

| Project or component | Responsibility |
| --- | --- |
| `UserNotificationSystem.Domain` | Core user entity. |
| `UserNotificationSystem.Application` | Contracts and models shared across layers: `IUserRepository`, message sender contract, rowversion thresholds, batches, and pages. |
| `UserNotificationSystem.Infrastructure` | Dapper-based SQL repository, Azure Service Bus message sender, dependency registration, and startup execution of embedded SQL scripts. |
| `UserNotificationSystem.Functions` | Azure Functions host, timer trigger, Durable orchestrator, orchestration activities, configuration, and Service Bus consumer. |
| `UserNotificationSystem.Tests` | xUnit v3 unit tests using Moq for isolated tests of configuration, activities, processing, and orchestration. |
| `Aspire/UserNotificationSystem.AppHost` | Local development topology for the Functions app, SQL Server, Azure Storage emulator, and Service Bus emulator. |

### Functions and activities

- **`NotificationTimerFunction`** runs every 15 minutes, checks for an existing pending or running notification orchestration, and starts a run only when one is not already active.
- **`NotificationOrchestratorFunction`** obtains configuration and the rowversion threshold, asks for batches, starts all batch activities with the configured retry policy, logs completion progress, and saves the checkpoint after fan-in succeeds.
- **`GetNotificationProcessingOptionsActivity`** returns the validated processing and retry configuration to the orchestrator.
- **`GetRowVersionThresholdActivity`** reads the last processed and latest available rowversions.
- **`GetUserRowVersionBatchesActivity`** turns the unprocessed rowversion range into batch boundaries.
- **`ProcessUsersInBatchActivity`** reads every page in the batch, sends a `UserNotificationMessage` for each user whose `NotificationFlag` is true, and logs failures with run and batch identifiers.
- **`SetLatestRowversionProcessedActivity`** persists the new checkpoint after all batches complete.
- **`NotificationMessageFunction`** consumes messages from the `notifications` queue and currently logs the received message. It is a sample consumer; it does not call an email, SMS, or push notification provider.

### SQL scripts

The scripts are embedded in `UserNotificationSystem.Infrastructure` and applied by `SqlScriptStartupService`:

- `CreateTables.sql` creates or updates the user and checkpoint tables.
- `GetRowVersionThreshold.sql` returns the last processed rowversion and the latest user rowversion.
- `GetUserRowVersionBatches.sql` returns rowversion boundaries for each batch.
- `GetUserRowVersionRangePage.sql` returns one page of users and its continuation rowversion inside a batch.
- `SetLatestRowversionProcessed.sql` updates the persisted checkpoint.
- `SeedDevelopment.sql` adds sample data in Development only.

## Configuration

Processing settings are in [`src/UserNotificationSystem.Functions/appsettings.json`](src/UserNotificationSystem.Functions/appsettings.json). The options are validated when the Functions host starts.

| Setting | Current value | Purpose |
| --- | ---: | --- |
| `NotificationProcessing:BatchSize` | `100000` | Maximum number of rowversion records represented by a batch. |
| `NotificationProcessing:PageSize` | `1000` | Number of user records fetched per SQL page. |
| `NotificationProcessing:Retry:MaxNumberOfAttempts` | `3` | Maximum attempts configured for a batch activity. |
| `NotificationProcessing:Retry:FirstRetryIntervalSeconds` | `5` | Initial retry interval. |
| `NotificationProcessing:Retry:BackoffCoefficient` | `2` | Retry interval growth factor. |
| `NotificationProcessing:Retry:MaxRetryIntervalSeconds` | `60` | Maximum retry interval. |
| `NotificationProcessing:Retry:RetryTimeoutSeconds` | `300` | Retry policy timeout. |

The local connection settings are supplied by Aspire. When hosting the Functions app separately, configure the `RecordsDb` SQL connection string, Azure Functions host storage (`AzureWebJobsStorage`), the `servicebus` connection string used by the message sender, and `ServiceBusConnection` for the queue trigger.
