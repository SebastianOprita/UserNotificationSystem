using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using UserNotificationSystem.Application.Repositories;
using UserNotificationSystem.Application.Repositories.Models;

namespace UserNotificationSystem.Functions.Activities;

public sealed class GetRowVersionThresholdActivity(
    IUserRepository userRepository,
    ILogger<GetRowVersionThresholdActivity> logger)
{
    [Function(nameof(GetRowVersionThresholdActivity))]
    public async Task<RowVersionThreshold> Run([ActivityTrigger] string runId)
    {
        try
        {
            return await userRepository.GetRowVersionThresholdAsync();
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Run {RunId} failed to retrieve the rowversion threshold.",
                runId);
            throw;
        }
    }
}
