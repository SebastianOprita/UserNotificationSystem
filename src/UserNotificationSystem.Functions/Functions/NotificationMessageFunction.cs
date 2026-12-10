using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace UserNotificationSystem.Functions.Functions;

public sealed class NotificationMessageFunction(
    ILogger<NotificationMessageFunction> logger)
{
    [Function(nameof(NotificationMessageFunction))]
    public void Run(
        [ServiceBusTrigger("notifications", Connection = "ServiceBusConnection")]
        string message)
    {
        try
        {
            logger.LogInformation("Received notification message from Service Bus: {Message}", message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed while handling a notification message from Service Bus.");
            throw;
        }
    }
}
