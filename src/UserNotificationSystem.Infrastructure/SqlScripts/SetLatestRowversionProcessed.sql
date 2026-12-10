CREATE OR ALTER PROCEDURE dbo.SetLatestRowversionProcessed
    @LatestRowversionProcessed BINARY(8)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.LatestRowversionProcessed WITH (UPDLOCK, HOLDLOCK)
        WHERE SingletonId = 1
    )
    BEGIN
        UPDATE dbo.LatestRowversionProcessed
        SET LatestRowversion = @LatestRowversionProcessed,
            DatetimeUtc = SYSUTCDATETIME()
        WHERE SingletonId = 1
          AND @LatestRowversionProcessed >= LatestRowversion;
    END
    ELSE
    BEGIN
        INSERT INTO dbo.LatestRowversionProcessed
            (SingletonId, LatestRowversion, DatetimeUtc)
        VALUES
            (1, @LatestRowversionProcessed, SYSUTCDATETIME());
    END;

    COMMIT TRANSACTION;
END;
GO

