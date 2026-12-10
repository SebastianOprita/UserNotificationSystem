using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.Logging;

namespace UserNotificationSystem.Functions.Functions;

public sealed class NotificationTimerFunction(
    ILogger<NotificationTimerFunction> logger)
{
    [Function(nameof(NotificationTimerFunction))]
    public async Task Run(
        [TimerTrigger("0 */15 * * * *")] TimerInfo timerInfo,
        [DurableClient] DurableTaskClient durableTaskClient)
    {
        try
        {
            var query = new OrchestrationQuery
            {
                Statuses =
                [
                    OrchestrationRuntimeStatus.Pending,
                    OrchestrationRuntimeStatus.Running
                ],
                FetchInputsAndOutputs = false
            };

            await foreach (var instance in durableTaskClient.GetAllInstancesAsync(query))
            {
                if (instance.Name == nameof(NotificationOrchestratorFunction))
                {
                    logger.LogInformation(
                        "Skipping timer tick because notification orchestration {InstanceId} is {Status}.",
                        instance.InstanceId,
                        instance.RuntimeStatus);
                    return;
                }
            }

            var instanceId = await durableTaskClient.ScheduleNewOrchestrationInstanceAsync(
                nameof(NotificationOrchestratorFunction));

            logger.LogInformation(
                "Started notification orchestration {InstanceId}.",
                instanceId);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Failed to query or start the notification orchestration from the timer trigger.");
            throw;
        }
    }
}
