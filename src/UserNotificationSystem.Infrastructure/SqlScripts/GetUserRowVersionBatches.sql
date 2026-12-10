CREATE OR ALTER PROCEDURE dbo.GetUserRowVersionBatches
    @LatestRowversionProcessed BINARY(8),
    @LatestRowVersion BINARY(8),
    @BatchSize INT
AS
BEGIN
    SET NOCOUNT ON;

    IF @BatchSize <= 0
        THROW 50001, 'Batch size must be greater than zero.', 1;

    ;WITH RowsInRange AS
    (
        SELECT
            RowVersion,
            ROW_NUMBER() OVER (ORDER BY RowVersion) AS RowNumber
        FROM dbo.[User]
        WHERE RowVersion > @LatestRowversionProcessed
          AND RowVersion <= @LatestRowVersion
    ),
    NumberedRows AS
    (
        SELECT
            RowVersion,
            ((RowNumber - 1) / @BatchSize) + 1 AS BatchNumber
        FROM RowsInRange
    ),
    BatchBounds AS
    (
        SELECT
            BatchNumber,
            MAX(RowVersion) AS RowVersionEnd
        FROM NumberedRows
        GROUP BY BatchNumber
    )
    SELECT
        LAG(RowVersionEnd, 1, @LatestRowversionProcessed)
            OVER (ORDER BY BatchNumber) AS RowVersionStart,
        RowVersionEnd
    FROM BatchBounds
    ORDER BY BatchNumber;
END;
GO
