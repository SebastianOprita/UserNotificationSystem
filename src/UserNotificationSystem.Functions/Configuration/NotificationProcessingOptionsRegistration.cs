using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace UserNotificationSystem.Functions.Configuration;

public static class NotificationProcessingOptionsRegistration
{
    public static IServiceCollection AddNotificationProcessingOptions(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services
            .AddOptions<NotificationProcessingOptions>()
            .Bind(configuration.GetSection(NotificationProcessingOptions.SectionName))
            .Validate(options => options.BatchSize > 0, "BatchSize must be greater than zero.")
            .Validate(options => options.PageSize > 0, "PageSize must be greater than zero.")
            .Validate(
                options => options.Retry is { MaxNumberOfAttempts: > 0 },
                "Retry.MaxNumberOfAttempts must be greater than zero.")
            .Validate(
                options => options.Retry is { FirstRetryIntervalSeconds: > 0 },
                "Retry.FirstRetryIntervalSeconds must be greater than zero.")
            .Validate(
                options => options.Retry is { BackoffCoefficient: >= 1 },
                "Retry.BackoffCoefficient must be at least one.")
            .Validate(
                options => options.Retry is { } retry
                    && retry.MaxRetryIntervalSeconds >= retry.FirstRetryIntervalSeconds,
                "Retry.MaxRetryIntervalSeconds must be greater than or equal to Retry.FirstRetryIntervalSeconds.")
            .Validate(
                options => options.Retry is { } retry
                    && retry.RetryTimeoutSeconds >= retry.FirstRetryIntervalSeconds,
                "Retry.RetryTimeoutSeconds must be greater than or equal to Retry.FirstRetryIntervalSeconds.")
            .ValidateOnStart();

        return services;
    }
}
