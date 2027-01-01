using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Course.Infrastructure.Tests;

public partial class CourseQuizAttemptResultMigrationTests
{
   private const string GrantMigrationId = "20261229192356_LearnerCourseGrants";

   [Test]
   public async Task F01_Grant_migration_preserves_quiz_attempts_and_requires_an_exact_pair_after_each_upgrade()
   {
      await using var database = await CreateVerifiedDisposableDatabaseAsync("f01grants");
      await database.MigrateToAsync(TargetMigrationId);
      var seeded = await SeedSyntheticCourseAndQuizzesAsync(database);
      var attemptId = Guid.NewGuid();
      const string learner = "Synthetic-Learner";

      await using (var db = database.NewContext())
      {
         db.QuizAttemptResults.Add(CourseQuizAttemptResult.Record(attemptId, seeded.PrimaryQuiz, learner,
            new[] { 0, 1, 0 }, SampleAttemptedAtUtc));
         await db.SaveChangesAsync();
         Assert.That(await db.Database.GetPendingMigrationsAsync(), Is.EqualTo(new[] { GrantMigrationId, ProgressMigrationId }));
      }

      await database.MigrateToAsync(GrantMigrationId);
      await using (var db = database.NewContext())
      {
         Assert.That(await db.Database.GetPendingMigrationsAsync(), Is.EqualTo(new[] { ProgressMigrationId }));
         var access = new LearnerCourseAccess(db);
         Assert.That(await access.HasLearnerAccessAsync(learner, seeded.CourseId), Is.False);
         db.LearnerCourseGrants.Add(new LearnerCourseGrant(learner, seeded.CourseId));
         await db.SaveChangesAsync();
      }

      await using (var db = database.NewContext())
      {
         var access = new LearnerCourseAccess(db);
         Assert.That(await access.HasLearnerAccessAsync(learner, seeded.CourseId), Is.True);
         Assert.That(await access.HasLearnerAccessAsync(learner.ToLowerInvariant(), seeded.CourseId), Is.False);
         Assert.That(await access.HasLearnerAccessAsync(learner + " ", seeded.CourseId), Is.False);
         Assert.That(await access.HasLearnerAccessAsync(null, seeded.CourseId), Is.False);
         Assert.That(await access.HasLearnerAccessAsync(learner, Guid.Empty), Is.False);
         Assert.That(await access.HasLearnerAccessAsync(learner, Guid.NewGuid()), Is.False);
      }

      await database.MigrateToAsync(TargetMigrationId);
      await using (var connection = await database.OpenConnectionAsync())
      {
         Assert.That(await ObjectExistsAsync(connection, "dbo.LearnerCourseGrants", "U"), Is.False);
         Assert.That((await ReadMigrationHistoryAsync(connection))[^1], Is.EqualTo(TargetMigrationId));
      }
      await VerifyPreservedAttemptAsync();

      await database.MigrateToAsync(GrantMigrationId);
      await using (var db = database.NewContext())
      {
         Assert.That(await new LearnerCourseAccess(db).HasLearnerAccessAsync(learner, seeded.CourseId), Is.False);
         Assert.That(await db.Database.GetPendingMigrationsAsync(), Is.EqualTo(new[] { ProgressMigrationId }));
      }
      await VerifyPreservedAttemptAsync();

      async Task VerifyPreservedAttemptAsync()
      {
         await using var db = database.NewContext();
         var attempt = await db.QuizAttemptResults.AsNoTracking().SingleAsync();
         Assert.That(attempt.AttemptId, Is.EqualTo(attemptId));
         Assert.That(attempt.QuizId, Is.EqualTo(seeded.PrimaryQuiz.Id));
         Assert.That(attempt.LearnerSubject, Is.EqualTo(learner));
         Assert.That(attempt.CorrectAnswerCount, Is.EqualTo(2));
         Assert.That(attempt.AttemptedAtUtc, Is.EqualTo(SampleAttemptedAtUtc));
         Assert.That(await db.Courses.AnyAsync(i => i.Id == seeded.CourseId), Is.True);
      }
   }

   [Test]
   public async Task F01_Case_distinct_subjects_can_hold_grants_for_one_course_in_one_context()
   {
      await using var database = await CreateVerifiedDisposableDatabaseAsync("f01case");
      await database.MigrateToAsync(GrantMigrationId);
      var seeded = await SeedSyntheticCourseAndQuizzesAsync(database);
      var lower = new string('a', 450);
      var upper = "A" + lower[1..];
      await using (var db = database.NewContext())
      {
         db.LearnerCourseGrants.Add(new LearnerCourseGrant(lower, seeded.CourseId));
         db.LearnerCourseGrants.Add(new LearnerCourseGrant(upper, seeded.CourseId));
         await db.SaveChangesAsync();
      }
      await using var read = database.NewContext();
      Assert.That(await read.LearnerCourseGrants.CountAsync(), Is.EqualTo(2));
      Assert.That(await read.HasLearnerAccessAsync(lower, seeded.CourseId), Is.True);
      Assert.That(await read.HasLearnerAccessAsync(upper, seeded.CourseId), Is.True);
   }
}
