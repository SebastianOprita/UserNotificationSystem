namespace UserNotificationSystem.Domain;

public sealed record User(
    int UserId,
    string UserName,
    string UserEmail,
    string? DataValue,
    bool NotificationFlag,
    byte[] RowVersion);
