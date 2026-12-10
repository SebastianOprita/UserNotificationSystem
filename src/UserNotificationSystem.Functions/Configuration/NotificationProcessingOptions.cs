namespace UserNotificationSystem.Functions.Configuration;

public sealed class NotificationProcessingOptions
{
    public const string SectionName = "NotificationProcessing";

    public int BatchSize { get; set; } = 100000;

    public int PageSize { get; set; } = 1000;

    public NotificationRetryOptions Retry { get; set; } = new();
}

public sealed class NotificationRetryOptions
{
    public int MaxNumberOfAttempts { get; set; } = 3;

    public int FirstRetryIntervalSeconds { get; set; } = 5;

    public double BackoffCoefficient { get; set; } = 2;

    public int MaxRetryIntervalSeconds { get; set; } = 60;

    public int RetryTimeoutSeconds { get; set; } = 300;
}
