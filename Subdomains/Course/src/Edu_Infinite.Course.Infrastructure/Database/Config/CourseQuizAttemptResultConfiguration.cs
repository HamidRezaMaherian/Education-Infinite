using Edu_Infinite.Course.Core.Aggregates.Course;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Edu_Infinite.Course.Infrastructure.Database.Config
{
   internal class CourseQuizAttemptResultConfiguration : IEntityTypeConfiguration<CourseQuizAttemptResult>
   {
      public void Configure(EntityTypeBuilder<CourseQuizAttemptResult> builder)
      {
         builder.ToTable("QuizAttemptResults", table =>
         {
            table.HasCheckConstraint(
               "CK_QuizAttemptResults_Counts",
               "\"TotalQuestionCount\" >= 1 AND \"CorrectAnswerCount\" >= 0 AND \"CorrectAnswerCount\" <= \"TotalQuestionCount\"");
            table.HasCheckConstraint("CK_QuizAttemptResults_LearnerSubject", "\"LearnerSubject\" <> ''");
         });

         // The attempt identity is the primary key, so uniqueness is enforced by the database.
         builder.HasKey(i => i.AttemptId);
         builder.Property(i => i.AttemptId).ValueGeneratedNever();
         builder.Property(i => i.LearnerSubject).IsRequired().HasMaxLength(CourseQuizAttemptResult.LearnerSubjectMaxLength);
         builder.Property(i => i.TotalQuestionCount).IsRequired();
         builder.Property(i => i.CorrectAnswerCount).IsRequired();
         builder.Property(i => i.AttemptedAtUtc).IsRequired().HasConversion(
            value => value,
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
         builder.Ignore(i => i.Score);

         // No navigation to the quiz: results never load question content or answer keys.
         builder.HasOne<CourseQuiz>().WithMany().HasForeignKey(i => i.QuizId).IsRequired().OnDelete(DeleteBehavior.Restrict);
         builder.HasIndex(i => new { i.LearnerSubject, i.QuizId });
      }
   }
}
