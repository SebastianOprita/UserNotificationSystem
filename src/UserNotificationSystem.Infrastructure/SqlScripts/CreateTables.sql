IF OBJECT_ID(N'dbo.[User]', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.[User]
    (
        UserId       INT IDENTITY(1,1) NOT NULL,
        UserName     NVARCHAR(256) NOT NULL,
        UserEmail    NVARCHAR(320) NOT NULL,
        DataValue        NVARCHAR(MAX) NULL,
        NotificationFlag BIT NOT NULL CONSTRAINT DF_User_NotificationFlag DEFAULT (0),
        RowVersion       ROWVERSION NOT NULL,
        CONSTRAINT PK_User PRIMARY KEY CLUSTERED (UserId)
    );
END;
GO

IF COL_LENGTH(N'dbo.User', N'NotificationFlag') IS NULL
BEGIN
    ALTER TABLE dbo.[User]
        ADD NotificationFlag BIT NOT NULL
            CONSTRAINT DF_User_NotificationFlag DEFAULT (0);
END;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.[User]')
      AND name = N'IX_User_RowVersion'
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_User_RowVersion
        ON dbo.[User] (RowVersion);
END;
GO

IF OBJECT_ID(N'dbo.LatestRowversionProcessed', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LatestRowversionProcessed
    (
        SingletonId TINYINT NOT NULL
            CONSTRAINT DF_LatestRowversionProcessed_SingletonId DEFAULT (1),
        LatestRowversion BINARY(8) NOT NULL,
        DatetimeUtc DATETIME2(7) NOT NULL,
        CONSTRAINT PK_LatestRowversionProcessed PRIMARY KEY CLUSTERED (SingletonId),
        CONSTRAINT CK_LatestRowversionProcessed_Singleton CHECK (SingletonId = 1)
    );
END;
GO

IF OBJECT_ID(N'dbo.LatestRecordProcessed', N'U') IS NOT NULL
   AND NOT EXISTS
   (
       SELECT 1
       FROM dbo.LatestRowversionProcessed
       WHERE SingletonId = 1
   )
BEGIN
    INSERT INTO dbo.LatestRowversionProcessed
        (SingletonId, LatestRowversion, DatetimeUtc)
    SELECT TOP (1)
        1,
        LatestRowVersionProssessed,
        SYSUTCDATETIME()
    FROM dbo.LatestRecordProcessed
    WHERE SingletonId = 1;
END;
GO

