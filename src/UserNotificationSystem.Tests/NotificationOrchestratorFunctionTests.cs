using Microsoft.DurableTask;
using Microsoft.Extensions.Logging;
using Moq;
using UserNotificationSystem.Application.Repositories.Models;
using UserNotificationSystem.Functions.Activities;
using UserNotificationSystem.Functions.Configuration;
using UserNotificationSystem.Functions.Functions;
using Xunit;

namespace UserNotificationSystem.Tests;

public sealed class NotificationOrchestratorFunctionTests
{
    private const string RunId = "orchestration-run-123";

    [Fact]
    public async Task RunFansOutBatchesAppliesConfiguredRetryAndCheckpointsAfterAllComplete()
    {
        var logger = new CapturingLogger<NotificationOrchestratorFunctionTests>();
        var options = new NotificationProcessingOptions
        {
            BatchSize = 77,
            PageSize = 13,
            Retry = new NotificationRetryOptions
            {
                MaxNumberOfAttempts = 4,
                FirstRetryIntervalSeconds = 2,
                BackoffCoefficient = 3,
                MaxRetryIntervalSeconds = 12,
                RetryTimeoutSeconds = 30
            }
        };
        var latestRowVersion = Version(50);
        var threshold = new RowVersionThreshold(LatestRowversionProcessed: null, latestRowVersion);
        var batches = new[]
        {
            new RowVersionBatch(Version(0), Version(10)),
            new RowVersionBatch(Version(10), Version(20))
        };

        var context = CreateContext(logger, options, threshold, batches);
        GetUserRowVersionBatchesInput? batchRequest = null;
        context
            .Setup(x => x.CallActivityAsync<RowVersionBatch[]>(
                It.Is<TaskName>(name => name.Name == nameof(GetUserRowVersionBatchesActivity)),
                It.IsAny<object?>(),
                It.IsAny<TaskOptions?>()))
            .Callback<TaskName, object?, TaskOptions?>((_, input, _) =>
                batchRequest = Assert.IsType<GetUserRowVersionBatchesInput>(input))
            .ReturnsAsync(batches);

        var completions = batches
            .Select(_ => new TaskCompletionSource<object?>(
                TaskCreationOptions.RunContinuationsAsynchronously))
            .ToArray();
        var processCalls = new List<(ProcessUsersInBatchInput Input, TaskOptions Options)>();
        SetLatestRowversionProcessedInput? checkpointInput = null;
        var checkpointSawAllBatchesCompleted = false;

        context
            .Setup(x => x.CallActivityAsync(
                It.IsAny<TaskName>(),
                It.IsAny<object?>(),
                It.IsAny<TaskOptions?>()))
            .Returns((TaskName name, object? input, TaskOptions? taskOptions) =>
            {
                if (name.Name == nameof(ProcessUsersInBatchActivity))
                {
                    processCalls.Add((
                        Assert.IsType<ProcessUsersInBatchInput>(input),
                        Assert.IsType<TaskOptions>(taskOptions)));
                    return completions[processCalls.Count - 1].Task;
                }

                if (name.Name == nameof(SetLatestRowversionProcessedActivity))
                {
                    checkpointInput = Assert.IsType<SetLatestRowversionProcessedInput>(input);
                    checkpointSawAllBatchesCompleted = completions.All(
                        completion => completion.Task.IsCompletedSuccessfully);
                    return Task.CompletedTask;
                }

                throw new InvalidOperationException($"Unexpected activity: {name.Name}");
            });

        var orchestration = NotificationOrchestratorFunction.Run(context.Object);

        Assert.False(orchestration.IsCompleted);
        Assert.Equal(2, processCalls.Count);
        Assert.Null(checkpointInput);
        Assert.Equal(RunId, batchRequest?.RunId);
        Assert.Equal(77, batchRequest?.BatchSize);
        Assert.Equal(new byte[8], batchRequest?.LatestRowversionProcessed);
        Assert.Equal(latestRowVersion, batchRequest?.LatestRowVersion);

        Assert.Equal(new[] { 1, 2 }, processCalls.Select(call => call.Input.BatchNumber));
        Assert.All(processCalls, call =>
        {
            Assert.Equal(RunId, call.Input.RunId);
            Assert.Equal(2, call.Input.BatchCount);
            Assert.Equal(13, call.Input.PageSize);
        });

        var retryPolicy = processCalls[0].Options.Retry!.Policy!;
        Assert.Equal(4, retryPolicy.MaxNumberOfAttempts);
        Assert.Equal(TimeSpan.FromSeconds(2), retryPolicy.FirstRetryInterval);
        Assert.Equal(3, retryPolicy.BackoffCoefficient);
        Assert.Equal(TimeSpan.FromSeconds(12), retryPolicy.MaxRetryInterval);
        Assert.Equal(TimeSpan.FromSeconds(30), retryPolicy.RetryTimeout);
        Assert.All(processCalls, call => Assert.Equal(retryPolicy, call.Options.Retry!.Policy));

        completions[1].SetResult(null);
        completions[0].SetResult(null);
        await orchestration.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.NotNull(checkpointInput);
        Assert.Equal(RunId, checkpointInput.RunId);
        Assert.Equal(latestRowVersion, checkpointInput.LatestRowversionProcessed);
        Assert.True(checkpointSawAllBatchesCompleted);
        Assert.Contains(
            logger.Entries,
            entry => entry.Message.Contains("1 of 2 batches completed", StringComparison.Ordinal));
        Assert.Contains(
            logger.Entries,
            entry => entry.Message.Contains("2 of 2 batches completed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunSkipsBatchLookupAndCheckpointWhenThereIsNoLatestRowVersion()
    {
        var context = CreateContext(
            new CapturingLogger<NotificationOrchestratorFunctionTests>(),
            new NotificationProcessingOptions(),
            new RowVersionThreshold(LatestRowversionProcessed: null, LatestRowVersion: null),
            []);

        await NotificationOrchestratorFunction.Run(context.Object);

        context.Verify(
            x => x.CallActivityAsync<RowVersionBatch[]>(
                It.Is<TaskName>(name => name.Name == nameof(GetUserRowVersionBatchesActivity)),
                It.IsAny<object?>(),
                It.IsAny<TaskOptions?>()),
            Times.Never);
        context.Verify(
            x => x.CallActivityAsync(
                It.Is<TaskName>(name => name.Name == nameof(SetLatestRowversionProcessedActivity)),
                It.IsAny<object?>(),
                It.IsAny<TaskOptions?>()),
            Times.Never);
    }

    [Fact]
    public async Task RunLogsAndRethrowsFailedBatchWithoutAdvancingCheckpoint()
    {
        var logger = new CapturingLogger<NotificationOrchestratorFunctionTests>();
        var options = new NotificationProcessingOptions();
        var threshold = new RowVersionThreshold(Version(1), Version(20));
        var batch = new RowVersionBatch(Version(1), Version(20));
        var context = CreateContext(logger, options, threshold, [batch]);
        var failure = new InvalidOperationException("batch exhausted retries");
        var checkpointCalls = 0;

        context
            .Setup(x => x.CallActivityAsync<RowVersionBatch[]>(
                It.Is<TaskName>(name => name.Name == nameof(GetUserRowVersionBatchesActivity)),
                It.IsAny<object?>(),
                It.IsAny<TaskOptions?>()))
            .ReturnsAsync([batch]);
        context
            .Setup(x => x.CallActivityAsync(
                It.IsAny<TaskName>(),
                It.IsAny<object?>(),
                It.IsAny<TaskOptions?>()))
            .Returns((TaskName name, object? input, TaskOptions? _) =>
            {
                if (name.Name == nameof(ProcessUsersInBatchActivity))
                    return Task.FromException(failure);

                if (name.Name == nameof(SetLatestRowversionProcessedActivity))
                {
                    checkpointCalls++;
                    return Task.CompletedTask;
                }

                throw new InvalidOperationException($"Unexpected activity: {name.Name}");
            });

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => NotificationOrchestratorFunction.Run(context.Object));

        Assert.Same(failure, thrown);
        Assert.Equal(0, checkpointCalls);
        Assert.Contains(
            logger.Entries,
            entry => entry.Level == LogLevel.Error
                && ReferenceEquals(entry.Exception, failure)
                && entry.Message.Contains(RunId, StringComparison.Ordinal));
    }

    private static Mock<TaskOrchestrationContext> CreateContext(
        ILogger logger,
        NotificationProcessingOptions options,
        RowVersionThreshold threshold,
        RowVersionBatch[] batches)
    {
        var context = new Mock<TaskOrchestrationContext>();
        context.SetupGet(x => x.InstanceId).Returns(RunId);
        context.Setup(x => x.CreateReplaySafeLogger(It.IsAny<string>())).Returns(logger);
        context
            .Setup(x => x.CallActivityAsync<NotificationProcessingOptions>(
                It.Is<TaskName>(name => name.Name == nameof(GetNotificationProcessingOptionsActivity)),
                It.IsAny<object?>(),
                It.IsAny<TaskOptions?>()))
            .ReturnsAsync(options);
        context
            .Setup(x => x.CallActivityAsync<RowVersionThreshold>(
                It.Is<TaskName>(name => name.Name == nameof(GetRowVersionThresholdActivity)),
                It.IsAny<object?>(),
                It.IsAny<TaskOptions?>()))
            .ReturnsAsync(threshold);
        context
            .Setup(x => x.CallActivityAsync<RowVersionBatch[]>(
                It.Is<TaskName>(name => name.Name == nameof(GetUserRowVersionBatchesActivity)),
                It.IsAny<object?>(),
                It.IsAny<TaskOptions?>()))
            .ReturnsAsync(batches);

        return context;
    }

    private static byte[] Version(byte value) => [0, 0, 0, 0, 0, 0, 0, value];
}

