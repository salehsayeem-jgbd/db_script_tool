IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE t.name = N'Customer' AND s.name = N'dbo')
BEGIN
    CREATE TABLE [dbo].[Customer] (
        [Id] int IDENTITY(1,1) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [CreatedAt] datetime2(7) NOT NULL DEFAULT (sysutcdatetime()),
        [NameUpper] AS (upper([Name])),
        CONSTRAINT [PK_Customer] PRIMARY KEY ([Id])
    );
END
GO
