IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE t.name = N'Link]Table' AND s.name = N'my]schema')
BEGIN
    CREATE TABLE [my]]schema].[Link]]Table] (
        [Left Id] int NOT NULL,
        [Right]]Id] int NOT NULL,
        [Note] nvarchar(50) NULL,
        CONSTRAINT [PK_Link] PRIMARY KEY ([Left Id], [Right]]Id]),
        CONSTRAINT [FK_Link_A] FOREIGN KEY ([Left Id], [Right]]Id]) REFERENCES [my]]schema].[Other] ([A], [B])
    );
END
GO
