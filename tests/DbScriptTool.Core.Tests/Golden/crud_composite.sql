SELECT [Left Id],
       [Right]]Id],
       [Note]
FROM [my]]schema].[Link]]Table];

INSERT INTO [my]]schema].[Link]]Table] ([Left Id], [Right]]Id], [Note])
VALUES (@Left_Id, @Right_Id, @Note);

UPDATE [my]]schema].[Link]]Table]
SET [Note] = @Note
WHERE [Left Id] = @Left_Id
  AND [Right]]Id] = @Right_Id;

DELETE FROM [my]]schema].[Link]]Table]
WHERE [Left Id] = @Left_Id
  AND [Right]]Id] = @Right_Id;
