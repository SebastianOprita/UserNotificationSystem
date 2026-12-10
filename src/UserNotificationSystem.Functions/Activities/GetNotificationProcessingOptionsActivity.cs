using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UserNotificationSystem.Functions.Configuration;

namespace UserNotificationSystem.Functions.Activities;

public sealed class GetNotificationProcessingOptionsActivity(
    IOptions<NotificationProcessingOptions> processingOptions,
    ILogger<GetNotificationProcessingOptionsActivity> logger)
{
    [Function(nameof(GetNotificationProcessingOptionsActivity))]
    public Task<NotificationProcessingOptions> Run([ActivityTrigger] string runId)
    {
        try
        {
            var options = processingOptions.Value;

            logger.LogInformation(
                "Run {RunId} loaded notification settings: batch size {BatchSize}, page size {PageSize}, max attempts {MaxNumberOfAttempts}.",
                runId,
                options.BatchSize,
                options.PageSize,
                options.Retry.MaxNumberOfAttempts);

            return Task.FromResult(options);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Run {RunId} failed to load notification processing settings.",
                runId);
            throw;
        }
    }
}
