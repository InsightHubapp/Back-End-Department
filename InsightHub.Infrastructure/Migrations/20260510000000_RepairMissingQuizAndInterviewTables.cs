using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InsightHub.Migrations
{
    /// <summary>
    /// Repair migration. The model already contained QuizResults, QuizResultTracks, InterviewQuestions
    /// and InterviewQuestionOptions from 20260509193519_datatype_Changed onward, but no migration ever
    /// created those tables, so a fresh database failed at AddCombinedScoreToQuizResultTrack.
    /// Every statement is guarded with IF NOT EXISTS, so databases that already have the tables are untouched.
    /// QuizResultTracks is created without CombinedScore; the next migration adds that column.
    /// </summary>
    public partial class RepairMissingQuizAndInterviewTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='InterviewQuestions' AND xtype='U')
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
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='InterviewQuestionOptions' AND xtype='U')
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
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='QuizResults' AND xtype='U')
                BEGIN
                    CREATE TABLE [QuizResults] (
                        [Id] int NOT NULL IDENTITY,
                        [UserId] nvarchar(450) NOT NULL,
                        [CreatedAt] datetime2 NOT NULL,
                        CONSTRAINT [PK_QuizResults] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_QuizResults_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
                    );
                END
            ");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='QuizResultTracks' AND xtype='U')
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
                END
            ");

            migrationBuilder.Sql(@"IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name='IX_InterviewQuestionOptions_InterviewQuestionId' AND object_id = OBJECT_ID('InterviewQuestionOptions')) CREATE INDEX [IX_InterviewQuestionOptions_InterviewQuestionId] ON [InterviewQuestionOptions] ([InterviewQuestionId]);");
            migrationBuilder.Sql(@"IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name='IX_QuizResults_UserId' AND object_id = OBJECT_ID('QuizResults')) CREATE INDEX [IX_QuizResults_UserId] ON [QuizResults] ([UserId]);");
            migrationBuilder.Sql(@"IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name='IX_QuizResultTracks_QuizResultId' AND object_id = OBJECT_ID('QuizResultTracks')) CREATE INDEX [IX_QuizResultTracks_QuizResultId] ON [QuizResultTracks] ([QuizResultId]);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty: on databases where these tables existed before this migration,
            // dropping them here would delete real quiz results and interview questions.
        }
    }
}
