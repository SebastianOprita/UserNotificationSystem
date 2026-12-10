namespace UserNotificationSystem.Application.Repositories.Models;

public sealed record RowVersionThreshold(
    byte[]? LatestRowversionProcessed,
    byte[]? LatestRowVersion);
