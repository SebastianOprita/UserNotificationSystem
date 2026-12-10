using System.Threading;
using Moq;
using UserNotificationSystem.Application.Contracts.Messaging;
using UserNotificationSystem.Application.Repositories;
using UserNotificationSystem.Application.Repositories.Models;
using UserNotificationSystem.Domain;
using UserNotificationSystem.Functions.Activities;
using Xunit;

namespace UserNotificationSystem.Tests;

public sealed class ProcessUsersInBatchActivityTests
{
    [Fact]
    public async Task RunReadsAllPagesAndSendsOnlyFlaggedUsers()
    {
        var repository = new Mock<IUserRepository>();
        var sender = new Mock<IUserNotificationMessageSender>();
        var logger = new CapturingLogger<ProcessUsersInBatchActivity>();
        var activity = new ProcessUsersInBatchActivity(repository.Object, sender.Object, logger);

        var batch = new RowVersionBatch(Version(10), Version(20));
        var input = new ProcessUsersInBatchInput("run-42", 2, 3, batch, PageSize: 2);
        var continuation = Version(15);
        var flaggedFirstPageUser = UserRecord(1, "Alice", true, "alpha", Version(11));
        var unflaggedFirstPageUser = UserRecord(2, "Bob", false, "beta", Version(12));
        var flaggedSecondPageUser = UserRecord(3, "Carol", true, null, Version(18));
        var sentMessages = new List<UserNotificationMessage>();

        SetupPage(
            repository,
            input,
            continuation: null,
            new UserRowVersionBatchPage(
                [flaggedFirstPageUser, unflaggedFirstPageUser],
                continuation));
        SetupPage(
            repository,
            input,
            continuation,
            new UserRowVersionBatchPage([flaggedSecondPageUser], NextContinuationRowVersion: null));

        sender
            .Setup(x => x.SendNotificationMessage(It.IsAny<UserNotificationMessage>()))
            .Callback<UserNotificationMessage>(sentMessages.Add)
            .Returns(Task.CompletedTask);

        await activity.Run(input);

        Assert.Equal(2, sentMessages.Count);
        Assert.Equal(
            [flaggedFirstPageUser.UserId, flaggedSecondPageUser.UserId],
            sentMessages.Select(message => message.UserId));
        Assert.Equal(flaggedFirstPageUser.UserName, sentMessages[0].UserName);
        Assert.Equal(flaggedFirstPageUser.UserEmail, sentMessages[0].UserEmail);
        Assert.Equal(flaggedFirstPageUser.DataValue, sentMessages[0].DataValue);
        Assert.True(sentMessages[0].NotificationFlag);
        Assert.NotEqual(Guid.Empty, sentMessages[0].RecordId);
        Assert.Equal(flaggedSecondPageUser.DataValue, sentMessages[1].DataValue);

        repository.Verify(
            x => x.GetUserRowVersionBatchPageAsync(
                batch.RowVersionStart,
                batch.RowVersionEnd,
                input.PageSize,
                It.Is<byte[]?>(value => value == null),
                It.IsAny<CancellationToken>()),
            Times.Once);
        repository.Verify(
            x => x.GetUserRowVersionBatchPageAsync(
                batch.RowVersionStart,
                batch.RowVersionEnd,
                input.PageSize,
                It.Is<byte[]?>(value => value != null && value.SequenceEqual(continuation)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RunStopsOnAnEmptyPage()
    {
        var repository = new Mock<IUserRepository>();
        var sender = new Mock<IUserNotificationMessageSender>();
        var logger = new CapturingLogger<ProcessUsersInBatchActivity>();
        var activity = new ProcessUsersInBatchActivity(repository.Object, sender.Object, logger);
        var input = CreateInput();

        SetupPage(
            repository,
            input,
            continuation: null,
            new UserRowVersionBatchPage([], NextContinuationRowVersion: null));

        await activity.Run(input);

        sender.Verify(
            x => x.SendNotificationMessage(It.IsAny<UserNotificationMessage>()),
            Times.Never);
        repository.Verify(
            x => x.GetUserRowVersionBatchPageAsync(
                input.Batch.RowVersionStart,
                input.Batch.RowVersionEnd,
                input.PageSize,
                It.IsAny<byte[]?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RunStopsIfRepositoryRepeatsContinuationRowVersion()
    {
        var repository = new Mock<IUserRepository>();
        var sender = new Mock<IUserNotificationMessageSender>();
        var logger = new CapturingLogger<ProcessUsersInBatchActivity>();
        var activity = new ProcessUsersInBatchActivity(repository.Object, sender.Object, logger);
        var input = CreateInput();
        var continuation = Version(15);

        SetupPage(
            repository,
            input,
            continuation: null,
            new UserRowVersionBatchPage(
                [UserRecord(1, "Alice", true, "alpha", Version(11))],
                continuation));
        SetupPage(
            repository,
            input,
            continuation,
            new UserRowVersionBatchPage(
                [UserRecord(2, "Bob", true, "beta", Version(16))],
                continuation));

        sender
            .Setup(x => x.SendNotificationMessage(It.IsAny<UserNotificationMessage>()))
            .Returns(Task.CompletedTask);

        await activity.Run(input);

        repository.Verify(
            x => x.GetUserRowVersionBatchPageAsync(
                input.Batch.RowVersionStart,
                input.Batch.RowVersionEnd,
                input.PageSize,
                It.IsAny<byte[]?>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task RunLogsAndRethrowsWhenSendingFails()
    {
        var repository = new Mock<IUserRepository>();
        var sender = new Mock<IUserNotificationMessageSender>();
        var logger = new CapturingLogger<ProcessUsersInBatchActivity>();
        var activity = new ProcessUsersInBatchActivity(repository.Object, sender.Object, logger);
        var input = CreateInput();
        var failure = new InvalidOperationException("Service Bus unavailable");

        SetupPage(
            repository,
            input,
            continuation: null,
            new UserRowVersionBatchPage(
                [UserRecord(1, "Alice", true, "alpha", Version(11))],
                NextContinuationRowVersion: null));
        sender
            .Setup(x => x.SendNotificationMessage(It.IsAny<UserNotificationMessage>()))
            .ThrowsAsync(failure);

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => activity.Run(input));

        Assert.Same(failure, thrown);
        Assert.Contains(
            logger.Entries,
            entry => entry.Level == Microsoft.Extensions.Logging.LogLevel.Error
                && ReferenceEquals(entry.Exception, failure)
                && entry.Message.Contains("run-42", StringComparison.Ordinal)
                && entry.Message.Contains("batch 2 of 3", StringComparison.Ordinal));
    }

    private static ProcessUsersInBatchInput CreateInput() =>
        new(
            "run-42",
            BatchNumber: 2,
            BatchCount: 3,
            new RowVersionBatch(Version(10), Version(20)),
            PageSize: 2);

    private static void SetupPage(
        Mock<IUserRepository> repository,
        ProcessUsersInBatchInput input,
        byte[]? continuation,
        UserRowVersionBatchPage page)
    {
        repository
            .Setup(x => x.GetUserRowVersionBatchPageAsync(
                input.Batch.RowVersionStart,
                input.Batch.RowVersionEnd,
                input.PageSize,
                It.Is<byte[]?>(value => ArraysEqual(value, continuation)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(page);
    }

    private static bool ArraysEqual(byte[]? left, byte[]? right) =>
        left is null ? right is null : right is not null && left.SequenceEqual(right);

    private static User UserRecord(
        int id,
        string name,
        bool notificationFlag,
        string? dataValue,
        byte[] rowVersion) =>
        new(id, name, $"{name.ToLowerInvariant()}@example.com", dataValue, notificationFlag, rowVersion);

    private static byte[] Version(byte value) => [0, 0, 0, 0, 0, 0, 0, value];
}

