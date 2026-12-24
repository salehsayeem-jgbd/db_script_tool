SELECT [Message],
       [Level]
FROM [log].[Entry];

INSERT INTO [log].[Entry] ([Message], [Level])
VALUES (@Message, @Level);

-- UPDATE not generated: [log].[Entry] has no primary key to identify a row.

-- DELETE not generated: [log].[Entry] has no primary key to identify a row.
