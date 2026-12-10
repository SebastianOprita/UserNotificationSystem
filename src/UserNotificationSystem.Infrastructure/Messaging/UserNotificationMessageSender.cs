using Azure.Messaging.ServiceBus;
using UserNotificationSystem.Application.Contracts.Messaging;

namespace UserNotificationSystem.Infrastructure.Messaging;

public sealed class UserNotificationMessageSender(ServiceBusClient serviceBusClient)
    : IUserNotificationMessageSender
{
    private const string QueueName = "notifications";

    public async Task SendNotificationMessage(UserNotificationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        await using var sender = serviceBusClient.CreateSender(QueueName);
        var serviceBusMessage = new ServiceBusMessage(BinaryData.FromObjectAsJson(message))
        {
            ContentType = "application/json"
        };

        await sender.SendMessageAsync(serviceBusMessage);
    }
}
