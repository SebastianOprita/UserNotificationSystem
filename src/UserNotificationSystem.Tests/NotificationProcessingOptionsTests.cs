using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UserNotificationSystem.Functions.Configuration;
using Xunit;

namespace UserNotificationSystem.Tests;

public sealed class NotificationProcessingOptionsTests
{
    [Fact]
    public void RegistrationBindsBatchPageAndRetrySettings()
    {
        using var provider = CreateProvider(ValidSettings());

        var options = provider
            .GetRequiredService<IOptions<NotificationProcessingOptions>>()
            .Value;

        Assert.Equal(100_000, options.BatchSize);
        Assert.Equal(1_000, options.PageSize);
        Assert.Equal(3, options.Retry.MaxNumberOfAttempts);
        Assert.Equal(5, options.Retry.FirstRetryIntervalSeconds);
        Assert.Equal(2, options.Retry.BackoffCoefficient);
        Assert.Equal(60, options.Retry.MaxRetryIntervalSeconds);
        Assert.Equal(300, options.Retry.RetryTimeoutSeconds);
    }

    [Theory]
    [InlineData("NotificationProcessing:BatchSize", "0")]
    [InlineData("NotificationProcessing:PageSize", "0")]
    [InlineData("NotificationProcessing:Retry:MaxNumberOfAttempts", "0")]
    [InlineData("NotificationProcessing:Retry:FirstRetryIntervalSeconds", "0")]
    [InlineData("NotificationProcessing:Retry:BackoffCoefficient", "0.5")]
    [InlineData("NotificationProcessing:Retry:MaxRetryIntervalSeconds", "4")]
    [InlineData("NotificationProcessing:Retry:RetryTimeoutSeconds", "4")]
    public void RegistrationRejectsInvalidSettings(string key, string invalidValue)
    {
        var settings = ValidSettings();
        settings[key] = invalidValue;

        using var provider = CreateProvider(settings);

        Assert.Throws<OptionsValidationException>(() =>
        {
            _ = provider
                .GetRequiredService<IOptions<NotificationProcessingOptions>>()
                .Value;
        });
    }

    private static ServiceProvider CreateProvider(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        var services = new ServiceCollection();
        services.AddNotificationProcessingOptions(configuration);

        return services.BuildServiceProvider();
    }

    private static Dictionary<string, string?> ValidSettings() => new()
    {
        ["NotificationProcessing:BatchSize"] = "100000",
        ["NotificationProcessing:PageSize"] = "1000",
        ["NotificationProcessing:Retry:MaxNumberOfAttempts"] = "3",
        ["NotificationProcessing:Retry:FirstRetryIntervalSeconds"] = "5",
        ["NotificationProcessing:Retry:BackoffCoefficient"] = "2",
        ["NotificationProcessing:Retry:MaxRetryIntervalSeconds"] = "60",
        ["NotificationProcessing:Retry:RetryTimeoutSeconds"] = "300"
    };
}
