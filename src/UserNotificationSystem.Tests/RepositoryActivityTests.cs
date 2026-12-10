using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using UserNotificationSystem.Application.Repositories;
using UserNotificationSystem.Application.Repositories.Models;
using UserNotificationSystem.Functions.Activities;
using UserNotificationSystem.Functions.Configuration;
using Xunit;

namespace UserNotificationSystem.Tests;

public sealed class RepositoryActivityTests
{
    [Fact]
    public async Task GetThresholdActivityReturnsRepositoryThreshold()
    {
        var repository = new Mock<IUserRepository>();
        var expected = new RowVersionThreshold([1, 2, 3, 4, 5, 6, 7, 8], [2, 3, 4, 5, 6, 7, 8, 9]);
        repository
            .Setup(x => x.GetRowVersionThresholdAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var activity = new GetRowVersionThresholdActivity(
            repository.Object,
            NullLogger<GetRowVersionThresholdActivity>.Instance);

        var actual = await activity.Run("run-1");

        Assert.Same(expected, actual);
        repository.Verify(
            x => x.GetRowVersionThresholdAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetBatchesActivityForwardsRangeAndBatchSize()
    {
        var repository = new Mock<IUserRepository>();
        var start = new byte[] { 0, 0, 0, 0, 0, 0, 0, 1 };
        var end = new byte[] { 0, 0, 0, 0, 0, 0, 0, 9 };
        var expected = new[] { new RowVersionBatch(start, end) };
        repository
            .Setup(x => x.GetUserRowVersionBatchesAsync(
                start,
                end,
                500,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var activity = new GetUserRowVersionBatchesActivity(
            repository.Object,
            NullLogger<GetUserRowVersionBatchesActivity>.Instance);

        var actual = await activity.Run(new GetUserRowVersionBatchesInput("run-1", start, end, 500));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task SetCheckpointActivityForwardsRunCheckpoint()
    {
        var repository = new Mock<IUserRepository>();
        var latestRowVersion = new byte[] { 0, 0, 0, 0, 0, 0, 0, 9 };
        repository
            .Setup(x => x.SetLatestRowversionProcessedAsync(
                latestRowVersion,
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var activity = new SetLatestRowversionProcessedActivity(
            repository.Object,
            NullLogger<SetLatestRowversionProcessedActivity>.Instance);

        await activity.Run(new SetLatestRowversionProcessedInput("run-1", latestRowVersion));

        repository.Verify(
            x => x.SetLatestRowversionProcessedAsync(
                latestRowVersion,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task OptionsActivityReturnsConfiguredValues()
    {
        var options = new NotificationProcessingOptions
        {
            BatchSize = 321,
            PageSize = 123
        };
        var activity = new GetNotificationProcessingOptionsActivity(
            Options.Create(options),
            NullLogger<GetNotificationProcessingOptionsActivity>.Instance);

        var actual = await activity.Run("run-1");

        Assert.Same(options, actual);
    }
}
