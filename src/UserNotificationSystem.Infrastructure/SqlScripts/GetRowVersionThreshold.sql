CREATE OR ALTER PROCEDURE dbo.GetRowVersionThreshold
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        (SELECT TOP (1) LatestRowversion
         FROM dbo.LatestRowversionProcessed
         WHERE SingletonId = 1) AS LatestRowversionProcessed,
        (SELECT TOP (1) RowVersion
         FROM dbo.[User]
         ORDER BY RowVersion DESC) AS LatestRowVersion;
END;
GO
