using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using UserNotificationSystem.Domain;
using UserNotificationSystem.Application.Repositories.Models;
using UserNotificationSystem.Application.Repositories;

namespace UserNotificationSystem.Infrastructure.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly string _connectionString;

    public UserRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("RecordsDb")
            ?? throw new InvalidOperationException(
                "The 'RecordsDb' connection string is not configured.");
    }

    public async Task SetLatestRowversionProcessedAsync(
        byte[] latestRowVersionProcessed,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(latestRowVersionProcessed);
        EnsureRowVersion(latestRowVersionProcessed, nameof(latestRowVersionProcessed));

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "dbo.SetLatestRowversionProcessed",
            new { LatestRowversionProcessed = latestRowVersionProcessed },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));
    }

    public async Task<RowVersionThreshold> GetRowVersionThresholdAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        return await connection.QuerySingleAsync<RowVersionThreshold>(new CommandDefinition(
            "dbo.GetRowVersionThreshold",
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<RowVersionBatch>> GetUserRowVersionBatchesAsync(
        byte[] latestRowVersionProcessed,
        byte[] latestRowVersion,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(latestRowVersionProcessed);
        ArgumentNullException.ThrowIfNull(latestRowVersion);
        EnsureRowVersion(latestRowVersionProcessed, nameof(latestRowVersionProcessed));
        EnsureRowVersion(latestRowVersion, nameof(latestRowVersion));

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var rows = await connection.QueryAsync<RowVersionBatch>(new CommandDefinition(
            "dbo.GetUserRowVersionBatches",
            new
            {
                LatestRowversionProcessed = latestRowVersionProcessed,
                LatestRowVersion = latestRowVersion,
                BatchSize = batchSize
            },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));

        return rows.AsList();
    }

    public async Task<UserRowVersionBatchPage> GetUserRowVersionBatchPageAsync(
        byte[] rowVersionStart,
        byte[] rowVersionEnd,

        int pageSize,
        byte[]? continuationRowVersion = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rowVersionStart);
        ArgumentNullException.ThrowIfNull(rowVersionEnd);
        EnsureRowVersion(rowVersionStart, nameof(rowVersionStart));
        EnsureRowVersion(rowVersionEnd, nameof(rowVersionEnd));
        if (continuationRowVersion is not null)
            EnsureRowVersion(continuationRowVersion, nameof(continuationRowVersion));

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var parameters = new DynamicParameters();
        parameters.Add("RowVersionStart", rowVersionStart, DbType.Binary, size: 8);
        parameters.Add("RowVersionEnd", rowVersionEnd, DbType.Binary, size: 8);

        parameters.Add("PageSize", pageSize);
        parameters.Add("ContinuationRowVersion", continuationRowVersion, DbType.Binary, size: 8);
        parameters.Add("NextContinuationRowVersion", dbType: DbType.Binary,
            direction: ParameterDirection.Output, size: 8);

        var records = (await connection.QueryAsync<User>(new CommandDefinition(
            "dbo.GetUserRowVersionRangePage",
            parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken))).AsList();

        var nextContinuation = parameters.Get<byte[]?>("NextContinuationRowVersion");
        return new UserRowVersionBatchPage(records, nextContinuation);
    }

    private SqlConnection CreateConnection() => new(_connectionString);

    private static void EnsureRowVersion(byte[] value, string parameterName)
    {
        if (value.Length != 8)
            throw new ArgumentException("A SQL rowversion must contain exactly 8 bytes.", parameterName);
    }
}

