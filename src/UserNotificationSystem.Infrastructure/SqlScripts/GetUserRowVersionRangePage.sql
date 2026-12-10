CREATE OR ALTER PROCEDURE dbo.GetUserRowVersionRangePage
    @RowVersionStart BINARY(8),
    @RowVersionEnd BINARY(8),
    @PageSize INT,
    @ContinuationRowVersion BINARY(8) = NULL,
    @NextContinuationRowVersion BINARY(8) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    IF @PageSize <= 0
        THROW 50003, 'Page size must be greater than zero.', 1;

    DECLARE @Page TABLE
    (
        UserId INT NOT NULL,
        UserName NVARCHAR(256) NOT NULL,
        UserEmail NVARCHAR(320) NOT NULL,
        DataValue NVARCHAR(MAX) NULL,
        NotificationFlag BIT NOT NULL,
        RowVersion BINARY(8) NOT NULL
    );

    INSERT INTO @Page (UserId, UserName, UserEmail, DataValue, NotificationFlag, RowVersion)
    SELECT TOP (@PageSize)
        UserId,
        UserName,
        UserEmail,
        DataValue,
        NotificationFlag,
        RowVersion
    FROM dbo.[User]
    WHERE RowVersion > @RowVersionStart
      AND RowVersion <= @RowVersionEnd
      AND (@ContinuationRowVersion IS NULL OR RowVersion > @ContinuationRowVersion)
    ORDER BY RowVersion;

    SELECT @NextContinuationRowVersion = MAX(RowVersion)
    FROM @Page;

    SELECT
        UserId,
        UserName,
        UserEmail,
        DataValue,
        NotificationFlag,
        RowVersion
    FROM @Page
    ORDER BY RowVersion;
END;
GO




