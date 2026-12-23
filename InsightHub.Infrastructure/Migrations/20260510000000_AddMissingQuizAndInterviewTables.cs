using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InsightHub.Migrations
{
    /// <summary>
    /// Creates the tables and the column that were added to the model without a migration,
    /// so that the later migrations also work on an empty database.
    /// Every step checks first, because databases that already have them must stay unchanged.
    /// </summary>
    public partial class AddMissingQuizAndInterviewTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF COL_LENGTH(N'[AspNetUsers]', N'HasCompletedAssessment') IS NULL
    ALTER TABLE [AspNetUsers] ADD [HasCompletedAssessment] bit NOT NULL DEFAULT CAST(0 AS bit);");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[InterviewQuestions]') IS NULL
BEGIN
CREATE TABLE [InterviewQuestions] (
    [Id] int NOT NULL IDENTITY,
    [ExternalId] nvarchar(max) NOT NULL,
    [Question] nvarchar(max) NOT NULL,
    [Type] nvarchar(max) NOT NULL,
    [Difficulty] nvarchar(max) NOT NULL,
    [Explanation] nvarchar(max) NULL,
    [Category] nvarchar(max) NOT NULL,
    [Tags] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_InterviewQuestions] PRIMARY KEY ([Id])
);
END");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[InterviewQuestionOptions]') IS NULL
BEGIN
CREATE TABLE [InterviewQuestionOptions] (
    [Id] int NOT NULL IDENTITY,
    [Option] nvarchar(max) NOT NULL,
    [Number] int NOT NULL,
    [IsCorrect] bit NOT NULL,
    [InterviewQuestionId] int NOT NULL,
    CONSTRAINT [PK_InterviewQuestionOptions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_InterviewQuestionOptions_InterviewQuestions_InterviewQuestionId] FOREIGN KEY ([InterviewQuestionId]) REFERENCES [InterviewQuestions] ([Id]) ON DELETE CASCADE
);
CREATE INDEX [IX_InterviewQuestionOptions_InterviewQuestionId] ON [InterviewQuestionOptions] ([InterviewQuestionId]);
END");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[QuizResults]') IS NULL
BEGIN
CREATE TABLE [QuizResults] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_QuizResults] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_QuizResults_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
CREATE INDEX [IX_QuizResults_UserId] ON [QuizResults] ([UserId]);
END");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[QuizResultTracks]') IS NULL
BEGIN
CREATE TABLE [QuizResultTracks] (
    [Id] int NOT NULL IDENTITY,
    [QuizResultId] int NOT NULL,
    [TrackId] int NULL,
    [TrackName] nvarchar(max) NOT NULL,
    [Description] nvarchar(max) NOT NULL,
    [RequiredSkills] nvarchar(max) NOT NULL,
    [SimilarityMessage] nvarchar(max) NOT NULL,
    [MostCommonEnvironment] nvarchar(max) NOT NULL,
    [MostCommonCompanySize] nvarchar(max) NOT NULL,
    [Score] int NOT NULL,
    [MaxScore] int NOT NULL,
    [Percentage] float NOT NULL,
    [TrackSimilarityScore] float NOT NULL,
    [TotalEmployeesInTrack] int NOT NULL,
    [AvgTechnicalLevel] float NOT NULL,
    [AvgSoftSkills] float NOT NULL,
    [AvgSalarySatisfaction] float NOT NULL,
    [AvgWorkLifeBalance] float NOT NULL,
    [AvgYearsExperience] float NOT NULL,
    [AvgConsistency] float NOT NULL,
    [AvgAdaptability] float NOT NULL,
    [AvgTeamwork] float NOT NULL,
    [AvgProblemSolving] float NOT NULL,
    [AvgLearningProactivity] float NOT NULL,
    [AvgCommunication] float NOT NULL,
    [AvgPrioritization] float NOT NULL,
    [AvgOwnership] float NOT NULL,
    [AvgCollaboration] float NOT NULL,
    [AvgResilience] float NOT NULL,
    CONSTRAINT [PK_QuizResultTracks] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_QuizResultTracks_QuizResults_QuizResultId] FOREIGN KEY ([QuizResultId]) REFERENCES [QuizResults] ([Id]) ON DELETE CASCADE
);
CREATE INDEX [IX_QuizResultTracks_QuizResultId] ON [QuizResultTracks] ([QuizResultId]);
END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing is dropped: these tables may be older than this migration and hold real data.
        }
    }
}
