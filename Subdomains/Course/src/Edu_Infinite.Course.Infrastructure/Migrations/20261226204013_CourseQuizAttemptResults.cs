using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Edu_Infinite.Course.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CourseQuizAttemptResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QuizAttemptResults",
                columns: table => new
                {
                    AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuizId = table.Column<int>(type: "int", nullable: false),
                    LearnerSubject = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TotalQuestionCount = table.Column<int>(type: "int", nullable: false),
                    CorrectAnswerCount = table.Column<int>(type: "int", nullable: false),
                    AttemptedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuizAttemptResults", x => x.AttemptId);
                    table.CheckConstraint("CK_QuizAttemptResults_Counts", "\"TotalQuestionCount\" >= 1 AND \"CorrectAnswerCount\" >= 0 AND \"CorrectAnswerCount\" <= \"TotalQuestionCount\"");
                    table.CheckConstraint("CK_QuizAttemptResults_LearnerSubject", "\"LearnerSubject\" <> ''");
                    table.ForeignKey(
                        name: "FK_QuizAttemptResults_Quizzes_QuizId",
                        column: x => x.QuizId,
                        principalTable: "Quizzes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuizAttemptResults_LearnerSubject_QuizId",
                table: "QuizAttemptResults",
                columns: new[] { "LearnerSubject", "QuizId" });

            migrationBuilder.CreateIndex(
                name: "IX_QuizAttemptResults_QuizId",
                table: "QuizAttemptResults",
                column: "QuizId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuizAttemptResults");
        }
    }
}
