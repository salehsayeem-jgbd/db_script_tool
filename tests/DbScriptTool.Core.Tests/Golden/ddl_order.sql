IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE t.name = N'Order' AND s.name = N'dbo')
BEGIN
    CREATE TABLE [dbo].[Order] (
        [Id] int IDENTITY(1,1) NOT NULL,
        [CustomerId] int NOT NULL,
        [Total] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_Order] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Order_Customer] FOREIGN KEY ([CustomerId]) REFERENCES [dbo].[Customer] ([Id])
    );
END
GO
