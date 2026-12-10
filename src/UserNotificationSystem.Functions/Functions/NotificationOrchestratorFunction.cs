using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.Extensions.Logging;
using UserNotificationSystem.Application.Repositories.Models;
using UserNotificationSystem.Functions.Activities;
using UserNotificationSystem.Functions.Configuration;

namespace UserNotificationSystem.Functions.Functions;

public static class NotificationOrchestratorFunction
{
    [Function(nameof(NotificationOrchestratorFunction))]
    public static async Task Run([OrchestrationTrigger] TaskOrchestrationContext context)
    {
        var runId = context.InstanceId;
        var logger = context.CreateReplaySafeLogger(nameof(NotificationOrchestratorFunction));

        try
        {
            var options = await context.CallActivityAsync<NotificationProcessingOptions>(
                nameof(GetNotificationProcessingOptionsActivity),
                runId);

            var threshold = await context.CallActivityAsync<RowVersionThreshold>(
                nameof(GetRowVersionThresholdActivity),
                runId);

            var latestRowversionProcessed = threshold.LatestRowversionProcessed ?? new byte[8];
            var latestRowVersion = threshold.LatestRowVersion;

            logger.LogInformation(
                "Run {RunId} rowversion threshold starts at {RowVersionStart} and ends at {RowVersionEnd}.",
                runId,
                Convert.ToHexString(latestRowversionProcessed),
                latestRowVersion is null ? "none" : Convert.ToHexString(latestRowVersion));

            if (latestRowVersion is null)
                return;

            var batches = await context.CallActivityAsync<RowVersionBatch[]>(
                nameof(GetUserRowVersionBatchesActivity),
                new GetUserRowVersionBatchesInput(
                    runId,
                    latestRowversionProcessed,
                    latestRowVersion,
                    options.BatchSize));

            for (var batchIndex = 0; batchIndex < batches.Length; batchIndex++)
            {
                var batch = batches[batchIndex];
                logger.LogInformation(
                    "Run {RunId} batch {BatchNumber} of {BatchCount} has rowversion start {RowVersionStart} and end {RowVersionEnd}.",
                    runId,
                    batchIndex + 1,
                    batches.Length,
                    Convert.ToHexString(batch.RowVersionStart),
                    Convert.ToHexString(batch.RowVersionEnd));
            }

            var retryOptions = TaskOptions.FromRetryPolicy(
                new RetryPolicy(
                    options.Retry.MaxNumberOfAttempts,
                    TimeSpan.FromSeconds(options.Retry.FirstRetryIntervalSeconds),
                    options.Retry.BackoffCoefficient,
                    TimeSpan.FromSeconds(options.Retry.MaxRetryIntervalSeconds),
                    TimeSpan.FromSeconds(options.Retry.RetryTimeoutSeconds)));

            var processingTasks = batches
                .Select((batch, batchIndex) => context.CallActivityAsync(
                    nameof(ProcessUsersInBatchActivity),
                    new ProcessUsersInBatchInput(
                        runId,
                        batchIndex + 1,
                        batches.Length,
                        batch,
                        options.PageSize),
                    retryOptions))
                .ToArray();

            logger.LogInformation(
                "Run {RunId}: {BatchCount} batches started.",
                runId,
                processingTasks.Length);

            var remainingTasks = processingTasks.ToList();
            var completedBatchCount = 0;

            while (remainingTasks.Count > 0)
            {
                var completedTask = await Task.WhenAny(remainingTasks);
                await completedTask;

                remainingTasks.Remove(completedTask);
                completedBatchCount++;

                logger.LogInformation(
                    "Run {RunId}: {CompletedBatchCount} of {BatchCount} batches completed.",
                    runId,
                    completedBatchCount,
                    processingTasks.Length);
            }

            await context.CallActivityAsync(
                nameof(SetLatestRowversionProcessedActivity),
                new SetLatestRowversionProcessedInput(runId, latestRowVersion));
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Notification orchestration run {RunId} failed.",
                runId);
            throw;
        }
    }
}
