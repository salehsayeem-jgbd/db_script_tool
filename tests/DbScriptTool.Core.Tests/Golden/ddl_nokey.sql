IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE t.name = N'Entry' AND s.name = N'log')
BEGIN
    CREATE TABLE [log].[Entry] (
        [Message] nvarchar(max) NULL,
        [Level] tinyint NOT NULL DEFAULT ((0))
    );
END
GO
