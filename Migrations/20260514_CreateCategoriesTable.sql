IF OBJECT_ID(N'[dbo].[Categories]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Categories]
    (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [CategoryName] NVARCHAR(100) NOT NULL,
        [Description] NVARCHAR(1000) NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_Categories_CreatedAt] DEFAULT SYSUTCDATETIME(),
        [UpdatedAt] DATETIME2 NULL,
        CONSTRAINT [PK_Categories] PRIMARY KEY CLUSTERED ([Id] ASC)
    );

    CREATE UNIQUE INDEX [IX_Categories_CategoryName]
        ON [dbo].[Categories] ([CategoryName]);
END
GO

IF OBJECT_ID(N'[dbo].[Books]', N'U') IS NOT NULL
BEGIN
    INSERT INTO [dbo].[Categories] ([CategoryName], [Description], [CreatedAt], [UpdatedAt])
    SELECT DISTINCT
        LTRIM(RTRIM([b].[Category])) AS [CategoryName],
        NULL AS [Description],
        SYSUTCDATETIME() AS [CreatedAt],
        SYSUTCDATETIME() AS [UpdatedAt]
    FROM [dbo].[Books] AS [b]
    WHERE [b].[Category] IS NOT NULL
      AND LTRIM(RTRIM([b].[Category])) <> N''
      AND NOT EXISTS
      (
          SELECT 1
          FROM [dbo].[Categories] AS [c]
          WHERE [c].[CategoryName] = LTRIM(RTRIM([b].[Category]))
      );
END
