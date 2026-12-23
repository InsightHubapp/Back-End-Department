using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InsightHub.Migrations
{
    /// <summary>
    /// Unique indexes for data that must exist once, indexes for the lists, and birth dates without a time.
    /// The existing rows are prepared first. That removes duplicates and cannot be undone, so back up the database.
    /// </summary>
    public partial class UniqueResultsAndSyncIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Older versions of the mobile app saved local midnight as UTC, which is often the evening before.
            // The nearest midnight is the day that the user chose.
            migrationBuilder.Sql(@"
UPDATE [AspNetUsers] SET [BirthDate] = CAST(DATEADD(hour, 12, [BirthDate]) AS date)
WHERE CAST([BirthDate] AS time) <> '00:00' AND [BirthDate] < '9999-12-31';");

            // Only the newest result of a user is kept.
            migrationBuilder.Sql(@"
WITH [Ranked] AS (
    SELECT ROW_NUMBER() OVER (PARTITION BY [UserId] ORDER BY [CreatedAt] DESC, [Id] DESC) AS [Position]
    FROM [QuizResults]
)
DELETE FROM [Ranked] WHERE [Position] > 1;");

            // Articles come from the news API, so the few with an address that is too long to index are dropped.
            migrationBuilder.Sql(@"
DELETE FROM [NewsArticles] WHERE DATALENGTH([Url]) > 1700;

WITH [Ranked] AS (
    SELECT ROW_NUMBER() OVER (PARTITION BY [Url] ORDER BY [PublishedAt] DESC, [Id]) AS [Position]
    FROM [NewsArticles]
)
DELETE FROM [Ranked] WHERE [Position] > 1;

UPDATE [NewsArticles] SET [Track] = LEFT([Track], 100) WHERE DATALENGTH([Track]) > 200;
UPDATE [JobOffers] SET [Category] = LEFT([Category], 100) WHERE DATALENGTH([Category]) > 200;
UPDATE [InterviewQuestions] SET [Category] = LEFT([Category], 100) WHERE DATALENGTH([Category]) > 200;
UPDATE [InterviewQuestions] SET [ExternalId] = LEFT([ExternalId], 450) WHERE DATALENGTH([ExternalId]) > 900;");

            // Questions without an external id are not duplicates of each other.
            migrationBuilder.Sql(@"
WITH [Ranked] AS (
    SELECT ROW_NUMBER() OVER (PARTITION BY [ExternalId] ORDER BY [Id]) AS [Position]
    FROM [InterviewQuestions]
    WHERE [ExternalId] <> N''
)
DELETE FROM [Ranked] WHERE [Position] > 1;");

            // Databases that had this table before its migration may not have the index.
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_QuizResults_UserId] ON [QuizResults];");

            migrationBuilder.AlterColumn<string>(
                name: "Url",
                table: "NewsArticles",
                type: "nvarchar(850)",
                maxLength: 850,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Track",
                table: "NewsArticles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "JobOffers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ExternalId",
                table: "InterviewQuestions",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "InterviewQuestions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "BirthDate",
                table: "AspNetUsers",
                type: "date",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuizResults_UserId",
                table: "QuizResults",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NewsArticles_PublishedAt",
                table: "NewsArticles",
                column: "PublishedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NewsArticles_Track_PublishedAt",
                table: "NewsArticles",
                columns: new[] { "Track", "PublishedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_NewsArticles_Url",
                table: "NewsArticles",
                column: "Url",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobOffers_Category_CreatedDate",
                table: "JobOffers",
                columns: new[] { "Category", "CreatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_JobOffers_CreatedDate",
                table: "JobOffers",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_InterviewQuestions_Category",
                table: "InterviewQuestions",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_InterviewQuestions_ExternalId",
                table: "InterviewQuestions",
                column: "ExternalId",
                unique: true,
                filter: "[ExternalId] <> N''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_QuizResults_UserId",
                table: "QuizResults");

            migrationBuilder.DropIndex(
                name: "IX_NewsArticles_PublishedAt",
                table: "NewsArticles");

            migrationBuilder.DropIndex(
                name: "IX_NewsArticles_Track_PublishedAt",
                table: "NewsArticles");

            migrationBuilder.DropIndex(
                name: "IX_NewsArticles_Url",
                table: "NewsArticles");

            migrationBuilder.DropIndex(
                name: "IX_JobOffers_Category_CreatedDate",
                table: "JobOffers");

            migrationBuilder.DropIndex(
                name: "IX_JobOffers_CreatedDate",
                table: "JobOffers");

            migrationBuilder.DropIndex(
                name: "IX_InterviewQuestions_Category",
                table: "InterviewQuestions");

            migrationBuilder.DropIndex(
                name: "IX_InterviewQuestions_ExternalId",
                table: "InterviewQuestions");

            migrationBuilder.AlterColumn<string>(
                name: "Url",
                table: "NewsArticles",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(850)",
                oldMaxLength: 850);

            migrationBuilder.AlterColumn<string>(
                name: "Track",
                table: "NewsArticles",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "JobOffers",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ExternalId",
                table: "InterviewQuestions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldMaxLength: 450);

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "InterviewQuestions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<DateTime>(
                name: "BirthDate",
                table: "AspNetUsers",
                type: "datetime2",
                nullable: true,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuizResults_UserId",
                table: "QuizResults",
                column: "UserId");
        }
    }
}
