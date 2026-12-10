using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using UserNotificationSystem.Application.Repositories;
using UserNotificationSystem.Application.Repositories.Models;

namespace UserNotificationSystem.Functions.Activities;

public sealed record GetUserRowVersionBatchesInput(
    string RunId,
    byte[] LatestRowversionProcessed,
    byte[] LatestRowVersion,
    int BatchSize);

public sealed class GetUserRowVersionBatchesActivity(
    IUserRepository userRepository,
    ILogger<GetUserRowVersionBatchesActivity> logger)
{
    [Function(nameof(GetUserRowVersionBatchesActivity))]
    public async Task<RowVersionBatch[]> Run(
        [ActivityTrigger] GetUserRowVersionBatchesInput input)
    {
        try
        {
            var batches = await userRepository.GetUserRowVersionBatchesAsync(
                input.LatestRowversionProcessed,
                input.LatestRowVersion,
                input.BatchSize);

            return batches.ToArray();
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Run {RunId} failed to get rowversion batches for start {RowVersionStart} and end {RowVersionEnd}.",
                input.RunId,
                Convert.ToHexString(input.LatestRowversionProcessed),
                Convert.ToHexString(input.LatestRowVersion));
            throw;
        }
    }
}
