using System.Data;
using Microsoft.EntityFrameworkCore;

namespace ZenRead.Data;

public static class DatabaseSchemaFixes
{
    private const string MigrationHistoryTable = "__EFMigrationsHistory";
    private const string InitialMigrationId = "20260511073954_InitialCreate";
    private const string EfProductVersion = "9.0.0";

    public static async Task InitializeDatabaseAsync(AppDbContext context, CancellationToken cancellationToken = default)
    {
        var canConnect = await CanConnectAsync(context, cancellationToken);

        if (!canConnect)
        {
            await context.Database.MigrateAsync(cancellationToken);
            await EnsureBookMediaColumnsAsync(context, cancellationToken);
            await EnsureBookAiSummaryColumnsAsync(context, cancellationToken);
            await EnsureCategoriesTableAsync(context, cancellationToken);
            await SyncCategoriesFromBooksAsync(context, cancellationToken);
            return;
        }

        var hasHistoryTable = await TableExistsAsync(context, MigrationHistoryTable, cancellationToken);
        if (!hasHistoryTable)
        {
            var hasLegacySchema = await HasLegacyApplicationTablesAsync(context, cancellationToken);
            if (hasLegacySchema)
            {
                await EnsureBookMediaColumnsAsync(context, cancellationToken);
                await EnsureMigrationHistoryTableAsync(context, cancellationToken);
                await EnsureInitialMigrationRowAsync(context, cancellationToken);
            }
        }

        await context.Database.MigrateAsync(cancellationToken);
        await EnsureBookMediaColumnsAsync(context, cancellationToken);
        await EnsureBookAiSummaryColumnsAsync(context, cancellationToken);
        await EnsureCategoriesTableAsync(context, cancellationToken);
        await SyncCategoriesFromBooksAsync(context, cancellationToken);
    }

    public static async Task EnsureBookMediaColumnsAsync(AppDbContext context, CancellationToken cancellationToken = default)
    {
        var statements = new[]
        {
            "IF COL_LENGTH('dbo.Books', 'CoverImageFileName') IS NULL ALTER TABLE dbo.Books ADD CoverImageFileName nvarchar(255) NULL;",
            "IF COL_LENGTH('dbo.Books', 'CoverImageContentType') IS NULL ALTER TABLE dbo.Books ADD CoverImageContentType nvarchar(150) NULL;",
            "IF COL_LENGTH('dbo.Books', 'CoverImageData') IS NULL ALTER TABLE dbo.Books ADD CoverImageData varbinary(max) NULL;",
            "IF COL_LENGTH('dbo.Books', 'PdfFileName') IS NULL ALTER TABLE dbo.Books ADD PdfFileName nvarchar(255) NULL;",
            "IF COL_LENGTH('dbo.Books', 'PdfContentType') IS NULL ALTER TABLE dbo.Books ADD PdfContentType nvarchar(150) NULL;",
            "IF COL_LENGTH('dbo.Books', 'PdfData') IS NULL ALTER TABLE dbo.Books ADD PdfData varbinary(max) NULL;",
            "IF COL_LENGTH('dbo.Books', 'ExtractedText') IS NULL ALTER TABLE dbo.Books ADD ExtractedText nvarchar(max) NULL;"
        };

        foreach (var statement in statements)
        {
            await context.Database.ExecuteSqlRawAsync(statement, cancellationToken);
        }
    }

    public static async Task EnsureBookAiSummaryColumnsAsync(AppDbContext context, CancellationToken cancellationToken = default)
    {
        var statements = new[]
        {
            "IF COL_LENGTH('dbo.Books', 'AiShortSummary') IS NULL ALTER TABLE dbo.Books ADD AiShortSummary nvarchar(520) NULL;",
            "IF COL_LENGTH('dbo.Books', 'AiFullSummary') IS NULL ALTER TABLE dbo.Books ADD AiFullSummary nvarchar(max) NULL;",
            "IF COL_LENGTH('dbo.Books', 'AiMainCharactersJson') IS NULL ALTER TABLE dbo.Books ADD AiMainCharactersJson nvarchar(max) NULL;",
            "IF COL_LENGTH('dbo.Books', 'AiSummaryGenre') IS NULL ALTER TABLE dbo.Books ADD AiSummaryGenre nvarchar(80) NULL;",
            "IF COL_LENGTH('dbo.Books', 'AiHighlightsJson') IS NULL ALTER TABLE dbo.Books ADD AiHighlightsJson nvarchar(max) NULL;",
            "IF COL_LENGTH('dbo.Books', 'AiSummaryContextHash') IS NULL ALTER TABLE dbo.Books ADD AiSummaryContextHash nvarchar(64) NULL;",
            "IF COL_LENGTH('dbo.Books', 'AiSummaryGeneratedAt') IS NULL ALTER TABLE dbo.Books ADD AiSummaryGeneratedAt datetime2 NULL;"
        };

        foreach (var statement in statements)
        {
            await context.Database.ExecuteSqlRawAsync(statement, cancellationToken);
        }
    }

    public static async Task EnsureCategoriesTableAsync(AppDbContext context, CancellationToken cancellationToken = default)
    {
        const string sql = """
            IF OBJECT_ID(N'[dbo].[Categories]', N'U') IS NULL
            BEGIN
                CREATE TABLE [dbo].[Categories]
                (
                    [Id] INT IDENTITY(1,1) NOT NULL,
                    [CategoryName] NVARCHAR(100) NOT NULL,
                    [Description] NVARCHAR(1000) NULL,
                    [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_Categories_CreatedAt] DEFAULT SYSUTCDATETIME(),
                    [UpdatedAt] DATETIME2 NULL,
                    CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
                );

                CREATE UNIQUE INDEX [IX_Categories_CategoryName]
                    ON [dbo].[Categories] ([CategoryName]);
            END
            ELSE
            BEGIN
                IF COL_LENGTH('dbo.Categories', 'Description') IS NULL
                    ALTER TABLE [dbo].[Categories] ADD [Description] NVARCHAR(1000) NULL;

                IF COL_LENGTH('dbo.Categories', 'CreatedAt') IS NULL
                    ALTER TABLE [dbo].[Categories]
                    ADD [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_Categories_CreatedAt] DEFAULT SYSUTCDATETIME();

                IF COL_LENGTH('dbo.Categories', 'UpdatedAt') IS NULL
                    ALTER TABLE [dbo].[Categories] ADD [UpdatedAt] DATETIME2 NULL;

                IF NOT EXISTS
                (
                    SELECT 1
                    FROM sys.indexes
                    WHERE name = N'IX_Categories_CategoryName'
                      AND object_id = OBJECT_ID(N'[dbo].[Categories]')
                )
                BEGIN
                    CREATE UNIQUE INDEX [IX_Categories_CategoryName]
                        ON [dbo].[Categories] ([CategoryName]);
                END
            END
            """;

        await context.Database.ExecuteSqlRawAsync(sql, cancellationToken);
    }

    public static async Task SyncCategoriesFromBooksAsync(AppDbContext context, CancellationToken cancellationToken = default)
    {
        const string sql = """
            IF OBJECT_ID(N'[dbo].[Categories]', N'U') IS NOT NULL
               AND OBJECT_ID(N'[dbo].[Books]', N'U') IS NOT NULL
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
            """;

        await context.Database.ExecuteSqlRawAsync(sql, cancellationToken);
    }

    private static async Task<bool> CanConnectAsync(AppDbContext context, CancellationToken cancellationToken)
    {
        try
        {
            return await context.Database.CanConnectAsync(cancellationToken);
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> HasLegacyApplicationTablesAsync(AppDbContext context, CancellationToken cancellationToken)
    {
        return await TableExistsAsync(context, "Books", cancellationToken)
            || await TableExistsAsync(context, "Users", cancellationToken)
            || await TableExistsAsync(context, "Bookmarks", cancellationToken);
    }

    private static async Task<bool> TableExistsAsync(AppDbContext context, string tableName, CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT CASE
                    WHEN EXISTS (
                        SELECT 1
                        FROM INFORMATION_SCHEMA.TABLES
                        WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = @tableName
                    ) THEN 1 ELSE 0
                END
                """;

            var parameter = command.CreateParameter();
            parameter.ParameterName = "@tableName";
            parameter.Value = tableName;
            command.Parameters.Add(parameter);

            var result = await command.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt32(result) == 1;
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task EnsureMigrationHistoryTableAsync(AppDbContext context, CancellationToken cancellationToken)
    {
        const string sql = """
            IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NULL
            BEGIN
                CREATE TABLE [dbo].[__EFMigrationsHistory](
                    [MigrationId] nvarchar(150) NOT NULL,
                    [ProductVersion] nvarchar(32) NOT NULL,
                    CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
                );
            END
            """;

        await context.Database.ExecuteSqlRawAsync(sql, cancellationToken);
    }

    private static async Task EnsureInitialMigrationRowAsync(AppDbContext context, CancellationToken cancellationToken)
    {
        const string sql = """
            IF NOT EXISTS (
                SELECT 1
                FROM [dbo].[__EFMigrationsHistory]
                WHERE [MigrationId] = {0}
            )
            BEGIN
                INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
                VALUES ({0}, {1});
            END
            """;

        await context.Database.ExecuteSqlRawAsync(sql, [InitialMigrationId, EfProductVersion], cancellationToken);
    }
}
