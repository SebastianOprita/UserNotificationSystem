using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using UserNotificationSystem.Application.Repositories;

namespace UserNotificationSystem.Functions.Activities;

public sealed record SetLatestRowversionProcessedInput(string RunId, byte[] LatestRowversionProcessed);

public sealed class SetLatestRowversionProcessedActivity(
    IUserRepository userRepository,
    ILogger<SetLatestRowversionProcessedActivity> logger)
{
    [Function(nameof(SetLatestRowversionProcessedActivity))]
    public async Task Run([ActivityTrigger] SetLatestRowversionProcessedInput input)
    {
        try
        {
            await userRepository.SetLatestRowversionProcessedAsync(input.LatestRowversionProcessed);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Run {RunId} failed to save processed rowversion {RowVersion}.",
                input.RunId,
                Convert.ToHexString(input.LatestRowversionProcessed));
            throw;
        }
    }
}
