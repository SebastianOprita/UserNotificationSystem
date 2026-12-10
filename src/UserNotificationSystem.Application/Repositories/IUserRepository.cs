using UserNotificationSystem.Application.Repositories.Models;

namespace UserNotificationSystem.Application.Repositories;

public interface IUserRepository
{
    Task SetLatestRowversionProcessedAsync(byte[] latestRowVersionProcessed, CancellationToken cancellationToken = default);

    Task<RowVersionThreshold> GetRowVersionThresholdAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RowVersionBatch>> GetUserRowVersionBatchesAsync(
        byte[] latestRowVersionProcessed,
        byte[] latestRowVersion,
        int batchSize,
        CancellationToken cancellationToken = default);

    Task<UserRowVersionBatchPage> GetUserRowVersionBatchPageAsync(
        byte[] rowVersionStart,
        byte[] rowVersionEnd,

        int pageSize,
        byte[]? continuationRowVersion = null,
        CancellationToken cancellationToken = default);
}


