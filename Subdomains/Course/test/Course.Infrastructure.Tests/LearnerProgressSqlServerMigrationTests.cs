using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Interfaces;
using Edu_Infinite.Course.Infrastructure.Database;
using Edu_Infinite.Course.Infrastructure.Database.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Course.Infrastructure.Tests;

public partial class CourseQuizAttemptResultMigrationTests
{
   private const string ProgressMigrationId = "20270101220430_LearnerLessonCompletions";

   [Test]
   public async Task F08_Upgrade_rollback_and_reapply_preserve_earlier_course_and_quiz_data()
   {
      await using var disposableDb = await CreateVerifiedDisposableDatabaseAsync("f08_lifecycle");
      await disposableDb.MigrateToAsync(GrantMigrationId);

      var seeded = await SeedSyntheticCourseAndQuizzesAsync(disposableDb);
      var attemptId = Guid.NewGuid();
      const string learner = "Synthetic-F08-Learner";
      int lessonId;
      await using (var baselineContext = disposableDb.NewContext())
      {
         lessonId = await baselineContext.Contents.Where(c => c.SectionId == seeded.SectionId)
            .Select(c => c.Id).SingleAsync();
         var result = await new CourseQuizAttemptResultRepository(baselineContext).SaveAsync(
            CourseQuizAttemptResult.Record(attemptId, seeded.PrimaryQuiz, learner,
               new[] { 0, 1, 2 }, SampleAttemptedAtUtc));
         Assert.That(result.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
         baselineContext.LearnerCourseGrants.Add(new LearnerCourseGrant(learner, seeded.CourseId));
         await baselineContext.SaveChangesAsync();
         Assert.That(await baselineContext.Database.GetPendingMigrationsAsync(), Is.EqualTo(new[] { ProgressMigrationId }));
      }

      await using var connection = await disposableDb.OpenConnectionAsync();
      var baselineTables = await ReadUserTableNamesAsync(connection);
      var baselineHistory = await ReadMigrationHistoryAsync(connection);
      Assert.That(baselineTables, Does.Not.Contain("LearnerLessonCompletions"));
      Assert.That(baselineHistory[^1], Is.EqualTo(GrantMigrationId));

      await disposableDb.MigrateToAsync(ProgressMigrationId);
      Assert.That(await ReadUserTableNamesAsync(connection),
         Is.EquivalentTo(baselineTables.Append("LearnerLessonCompletions")));
      Assert.That(await ReadMigrationHistoryAsync(connection),
         Is.EqualTo(baselineHistory.Append(ProgressMigrationId)));
      var columns = await ReadTableColumnsAsync(connection, "LearnerLessonCompletions");
      Assert.That(columns, Is.EqualTo(new (string, string, short, byte, bool, bool, bool)[]
      {
         ("LearnerId", "nvarchar", 900, 0, false, false, false),
         ("LessonId", "int", 4, 0, false, false, false)
      }));

      await using (var upgradedContext = disposableDb.NewContext())
      {
         Assert.That(await upgradedContext.Database.GetPendingMigrationsAsync(), Is.Empty);
         Assert.That(await upgradedContext.Set<LearnerLessonCompletion>().CountAsync(), Is.Zero);
         upgradedContext.Set<LearnerLessonCompletion>().Add(new(learner, lessonId));
         await upgradedContext.SaveChangesAsync();
      }

      await using (var verifyContext = disposableDb.NewContext())
      {
         var completion = await verifyContext.Set<LearnerLessonCompletion>().AsNoTracking().SingleAsync();
         Assert.That((completion.LearnerId, completion.LessonId), Is.EqualTo((learner, lessonId)));
         Assert.That(await verifyContext.HasLearnerAccessAsync(learner, seeded.CourseId), Is.True);
         Assert.That(await verifyContext.LearnerCourseGrants.CountAsync(), Is.EqualTo(1));
         var quizAttempt = await new CourseQuizAttemptResultRepository(verifyContext).GetAsync(attemptId, learner);
         Assert.That(quizAttempt, Is.Not.Null);
         Assert.That(quizAttempt!.Score, Is.EqualTo(new CourseQuizScore(3, 3)));
      }

      // F08 Down intentionally drops completion rows only; AG-07 and earlier data must remain.
      await disposableDb.MigrateToAsync(GrantMigrationId);
      Assert.That(await ObjectExistsAsync(connection, "dbo.LearnerLessonCompletions", "U"), Is.False);
      Assert.That(await ReadUserTableNamesAsync(connection), Is.EqualTo(baselineTables));
      Assert.That(await ReadMigrationHistoryAsync(connection), Is.EqualTo(baselineHistory));
      await using (var rolledBackContext = disposableDb.NewContext())
      {
         Assert.That(await rolledBackContext.Database.GetPendingMigrationsAsync(), Is.EqualTo(new[] { ProgressMigrationId }));
         Assert.That(await rolledBackContext.Contents.AnyAsync(c => c.Id == lessonId && c.SectionId == seeded.SectionId), Is.True);
         Assert.That(await rolledBackContext.Courses.AnyAsync(c => c.Id == seeded.CourseId), Is.True);
         Assert.That(await rolledBackContext.HasLearnerAccessAsync(learner, seeded.CourseId), Is.True);
         Assert.That(await rolledBackContext.LearnerCourseGrants.CountAsync(), Is.EqualTo(1));
         var quizAttempt = await new CourseQuizAttemptResultRepository(rolledBackContext).GetAsync(attemptId, learner);
         Assert.That(quizAttempt, Is.Not.Null);
         Assert.That(quizAttempt!.AttemptedAtUtc, Is.EqualTo(SampleAttemptedAtUtc));
      }

      await disposableDb.MigrateToAsync(ProgressMigrationId);
      Assert.That(await ReadMigrationHistoryAsync(connection), Is.EqualTo(baselineHistory.Append(ProgressMigrationId)));
      await using (var reappliedContext = disposableDb.NewContext())
      {
         Assert.That(await reappliedContext.Set<LearnerLessonCompletion>().CountAsync(), Is.Zero);
         Assert.That(await reappliedContext.HasLearnerAccessAsync(learner, seeded.CourseId), Is.True);
         Assert.That(await reappliedContext.LearnerCourseGrants.CountAsync(), Is.EqualTo(1));
         var quizAttempt = await new CourseQuizAttemptResultRepository(reappliedContext).GetAsync(attemptId, learner);
         Assert.That(quizAttempt, Is.Not.Null);
         Assert.That(quizAttempt!.Score, Is.EqualTo(new CourseQuizScore(3, 3)));
         reappliedContext.Set<LearnerLessonCompletion>().Add(new(learner, lessonId));
         await reappliedContext.SaveChangesAsync();
      }

      await using var finalContext = disposableDb.NewContext();
      Assert.That(await finalContext.Set<LearnerLessonCompletion>().CountAsync(), Is.EqualTo(1));
      Assert.That(await finalContext.Database.GetPendingMigrationsAsync(), Is.Empty);
   }
}
