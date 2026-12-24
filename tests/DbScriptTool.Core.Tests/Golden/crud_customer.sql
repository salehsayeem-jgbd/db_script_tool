SELECT [Id],
       [Name],
       [CreatedAt],
       [NameUpper]
FROM [dbo].[Customer];

INSERT INTO [dbo].[Customer] ([Name], [CreatedAt])
VALUES (@Name, @CreatedAt);

UPDATE [dbo].[Customer]
SET [Name] = @Name,
    [CreatedAt] = @CreatedAt
WHERE [Id] = @Id;

DELETE FROM [dbo].[Customer]
WHERE [Id] = @Id;
