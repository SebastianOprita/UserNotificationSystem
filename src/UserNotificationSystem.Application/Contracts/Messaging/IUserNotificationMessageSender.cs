namespace UserNotificationSystem.Application.Contracts.Messaging;

public interface IUserNotificationMessageSender
{
    Task SendNotificationMessage(UserNotificationMessage message);
}
