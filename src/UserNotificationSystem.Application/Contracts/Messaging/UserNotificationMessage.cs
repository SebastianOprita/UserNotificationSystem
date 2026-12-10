namespace UserNotificationSystem.Application.Contracts.Messaging;

public sealed record UserNotificationMessage(
    Guid RecordId,
    int UserId,
    string UserName,
    string UserEmail,
    string? DataValue,
    bool NotificationFlag);
