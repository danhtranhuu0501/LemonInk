using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZenRead.Migrations
{
    /// <inheritdoc />
    public partial class AddBookAiSummaryCache : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiShortSummary') IS NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] ADD [AiShortSummary] nvarchar(520) NULL;
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiFullSummary') IS NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] ADD [AiFullSummary] nvarchar(max) NULL;
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiMainCharactersJson') IS NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] ADD [AiMainCharactersJson] nvarchar(max) NULL;
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiSummaryGenre') IS NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] ADD [AiSummaryGenre] nvarchar(80) NULL;
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiHighlightsJson') IS NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] ADD [AiHighlightsJson] nvarchar(max) NULL;
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiSummaryContextHash') IS NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] ADD [AiSummaryContextHash] nvarchar(64) NULL;
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiSummaryGeneratedAt') IS NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] ADD [AiSummaryGeneratedAt] datetime2 NULL;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiSummaryGeneratedAt') IS NOT NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] DROP COLUMN [AiSummaryGeneratedAt];
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiSummaryContextHash') IS NOT NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] DROP COLUMN [AiSummaryContextHash];
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiHighlightsJson') IS NOT NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] DROP COLUMN [AiHighlightsJson];
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiSummaryGenre') IS NOT NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] DROP COLUMN [AiSummaryGenre];
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiMainCharactersJson') IS NOT NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] DROP COLUMN [AiMainCharactersJson];
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiFullSummary') IS NOT NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] DROP COLUMN [AiFullSummary];
                END
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Books', 'AiShortSummary') IS NOT NULL
                BEGIN
                    ALTER TABLE [dbo].[Books] DROP COLUMN [AiShortSummary];
                END
                """);
        }
    }
}
