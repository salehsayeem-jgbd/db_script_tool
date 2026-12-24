SELECT [Id]
FROM [dbo].[Counter];

INSERT INTO [dbo].[Counter]
DEFAULT VALUES;

-- UPDATE not generated: [dbo].[Counter] has no non-key writable columns.

DELETE FROM [dbo].[Counter]
WHERE [Id] = @Id;
