namespace UserNotificationSystem.Application.Repositories.Models;

public sealed record RowVersionBatch(byte[] RowVersionStart, byte[] RowVersionEnd);
