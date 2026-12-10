using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using UserNotificationSystem.Application.Contracts.Messaging;
using UserNotificationSystem.Application.Repositories;
using UserNotificationSystem.Application.Repositories.Models;

namespace UserNotificationSystem.Functions.Activities;

public sealed record ProcessUsersInBatchInput(
    string RunId,
    int BatchNumber,
    int BatchCount,
    RowVersionBatch Batch,
    int PageSize);

public sealed class ProcessUsersInBatchActivity(
    IUserRepository userRepository,
    IUserNotificationMessageSender messageSender,
    ILogger<ProcessUsersInBatchActivity> logger)
{
    [Function(nameof(ProcessUsersInBatchActivity))]
    public async Task Run([ActivityTrigger] ProcessUsersInBatchInput input)
    {
        try
        {
            logger.LogInformation(
                "Run {RunId} starting batch {BatchNumber} of {BatchCount} for rowversion start {RowVersionStart} and end {RowVersionEnd}.",
                input.RunId,
                input.BatchNumber,
                input.BatchCount,
                Convert.ToHexString(input.Batch.RowVersionStart),
                Convert.ToHexString(input.Batch.RowVersionEnd));

            byte[]? continuationRowVersion = null;

            while (true)
            {
                var page = await userRepository.GetUserRowVersionBatchPageAsync(
                    input.Batch.RowVersionStart,
                    input.Batch.RowVersionEnd,
                    input.PageSize,
                    continuationRowVersion);

                foreach (var user in page.Records)
                {
                    if (!user.NotificationFlag)
                        continue;

                    var message = new UserNotificationMessage(
                        RecordId: Guid.NewGuid(),
                        UserId: user.UserId,
                        UserName: user.UserName,
                        UserEmail: user.UserEmail,
                        DataValue: user.DataValue,
                        NotificationFlag: user.NotificationFlag);

                    await messageSender.SendNotificationMessage(message);
                }

                var nextContinuationRowVersion = page.NextContinuationRowVersion;
                if (nextContinuationRowVersion is null
                    || page.Records.Count == 0
                    || (continuationRowVersion is not null
                        && nextContinuationRowVersion.SequenceEqual(continuationRowVersion)))
                {
                    break;
                }

                continuationRowVersion = nextContinuationRowVersion;
            }

            logger.LogInformation(
                "Run {RunId} completed batch {BatchNumber} of {BatchCount}.",
                input.RunId,
                input.BatchNumber,
                input.BatchCount);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Run {RunId} failed batch {BatchNumber} of {BatchCount} for rowversion start {RowVersionStart} and end {RowVersionEnd}.",
                input.RunId,
                input.BatchNumber,
                input.BatchCount,
                Convert.ToHexString(input.Batch.RowVersionStart),
                Convert.ToHexString(input.Batch.RowVersionEnd));
            throw;
        }
    }
}
