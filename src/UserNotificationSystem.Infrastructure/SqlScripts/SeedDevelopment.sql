IF NOT EXISTS (SELECT 1 FROM dbo.[User] WHERE UserEmail = N'dev.user1@example.test')
BEGIN
    INSERT INTO dbo.[User] (UserName, UserEmail, DataValue, NotificationFlag)
    VALUES (N'Development User One', N'dev.user1@example.test', N'Seed record 1', 1);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.[User] WHERE UserEmail = N'dev.user2@example.test')
BEGIN
    INSERT INTO dbo.[User] (UserName, UserEmail, DataValue, NotificationFlag)
    VALUES (N'Development User Two', N'dev.user2@example.test', N'Seed record 2', 0);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.[User] WHERE UserEmail = N'dev.user3@example.test')
BEGIN
    INSERT INTO dbo.[User] (UserName, UserEmail, DataValue, NotificationFlag)
    VALUES (N'Development User Three', N'dev.user3@example.test', N'Seed record 3', 1);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.LatestRowversionProcessed WHERE SingletonId = 1)
BEGIN
    EXEC dbo.SetLatestRowversionProcessed
        @LatestRowversionProcessed = 0x0000000000000000;
END;
