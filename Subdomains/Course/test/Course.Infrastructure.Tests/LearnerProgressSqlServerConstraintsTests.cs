using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Infrastructure.Database;
using Edu_Infinite.Course.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel.ValueObjects;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Course.Infrastructure.Tests
{
   public partial class CourseQuizAttemptResultMigrationTests
   {
      [Test]
      public async Task F08Sql_Subject_case_is_preserved_in_the_key_and_in_progress_reads()
      {
         await using var database = await CreateVerifiedDisposableDatabaseAsync("f08case");
         var (courseId, first, second) = await SeedProgressLessonsAsync(database);
         var lower = new string('a', 450);
         var upper = "A" + lower[1..];

         await using (var db = database.NewContext())
         {
            var repository = new LearnerCourseProgressRepository(db);
            Assert.That(await repository.CompleteLessonAsync(lower, courseId, first), Is.True);
            Assert.That(await repository.GetProgressAsync(upper, courseId), Is.EqualTo(new CourseProgressSummary(0, 2)));
         }

         await using (var db = database.NewContext())
         {
            var repository = new LearnerCourseProgressRepository(db);
            Assert.That(await repository.CompleteLessonAsync(upper, courseId, first), Is.True);
            Assert.That(await repository.CompleteLessonAsync(upper, courseId, second), Is.True);
         }

         await using var read = database.NewContext();
         var progress = new LearnerCourseProgressRepository(read);
         Assert.That((await progress.GetProgressAsync(lower, courseId)).Percentage, Is.EqualTo(50m));
         Assert.That((await progress.GetProgressAsync(upper, courseId)).Percentage, Is.EqualTo(100m));
         Assert.That(await read.Set<LearnerLessonCompletion>().CountAsync(), Is.EqualTo(3));
      }

      [Test]
      public async Task F08Sql_Case_distinct_subjects_can_complete_the_same_lesson_in_one_context()
      {
         await using var database = await CreateVerifiedDisposableDatabaseAsync("f08tracking");
         var (courseId, lessonId, _) = await SeedProgressLessonsAsync(database);

         await using (var db = database.NewContext())
         {
            var repository = new LearnerCourseProgressRepository(db);
            Assert.That(await repository.CompleteLessonAsync("synthetic-learner", courseId, lessonId), Is.True);
            Assert.That(await repository.CompleteLessonAsync("Synthetic-learner", courseId, lessonId), Is.True);
         }

         await using var read = database.NewContext();
         Assert.That(await read.Set<LearnerLessonCompletion>().CountAsync(), Is.EqualTo(2));
      }

      [Test]
      public async Task F08Sql_The_primary_key_rejects_a_duplicate_pair_and_the_repository_replays_safely()
      {
         await using var database = await CreateVerifiedDisposableDatabaseAsync("f08duplicate");
         var (courseId, lessonId, _) = await SeedProgressLessonsAsync(database);
         const string learner = "synthetic-learner";

         await using (var db = database.NewContext())
            Assert.That(await new LearnerCourseProgressRepository(db).CompleteLessonAsync(learner, courseId, lessonId), Is.True);

         await using (var db = database.NewContext())
         {
            db.Set<LearnerLessonCompletion>().Add(new LearnerLessonCompletion(learner, lessonId));
            var failure = Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.That(failure!.InnerException, Is.InstanceOf<SqlException>());
            var sql = (SqlException)failure.InnerException!;
            Assert.That(sql.Number, Is.EqualTo(2627));
            Assert.That(sql.Message, Does.Contain("PK_LearnerLessonCompletions"));
         }

         await using var read = database.NewContext();
         var repository = new LearnerCourseProgressRepository(read);
         Assert.That(await repository.CompleteLessonAsync(learner, courseId, lessonId), Is.False);
         Assert.That(await repository.GetProgressAsync(learner, courseId), Is.EqualTo(new CourseProgressSummary(1, 2)));
         Assert.That(await read.Set<LearnerLessonCompletion>().CountAsync(), Is.EqualTo(1));
      }

      [Test]
      public async Task F08Sql_Two_writers_reaching_save_for_the_same_pair_record_one_completion()
      {
         await using var database = await CreateVerifiedDisposableDatabaseAsync("f08race");
         var (courseId, lessonId, _) = await SeedProgressLessonsAsync(database);
         var gate = new ProgressWriteGate();
         var options = new DbContextOptionsBuilder<CourseAppDbContext>()
            .UseSqlServer(database.ConnectionString, sql => sql.MigrationsHistoryTable(HistoryTableName))
            .AddInterceptors(gate).Options;
         using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

         async Task<bool> CompleteAsync()
         {
            await using var db = new CourseAppDbContext(options);
            return await new LearnerCourseProgressRepository(db)
               .CompleteLessonAsync("synthetic-learner", courseId, lessonId, timeout.Token);
         }

         var results = await Task.WhenAll(CompleteAsync(), CompleteAsync());
         Assert.That(results, Is.EquivalentTo(new[] { true, false }));
         await using var read = database.NewContext();
         Assert.That(await read.Set<LearnerLessonCompletion>().CountAsync(), Is.EqualTo(1));
         Assert.That(await new LearnerCourseProgressRepository(read).GetProgressAsync("synthetic-learner", courseId),
            Is.EqualTo(new CourseProgressSummary(1, 2)));
      }

      [Test]
      public async Task F08Sql_The_foreign_key_rejects_a_missing_lesson()
      {
         await using var database = await CreateVerifiedDisposableDatabaseAsync("f08missing");
         await database.MigrateToAsync(ProgressMigrationId);
         await using (var db = database.NewContext())
         {
            db.Set<LearnerLessonCompletion>().Add(new LearnerLessonCompletion("synthetic-learner", 1));
            var failure = Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.That(failure!.InnerException, Is.InstanceOf<SqlException>());
            var sql = (SqlException)failure.InnerException!;
            Assert.That(sql.Number, Is.EqualTo(547));
            Assert.That(sql.Message, Does.Contain("FK_LearnerLessonCompletions_Contents_LessonId"));
         }

         await using var read = database.NewContext();
         Assert.That(await read.Set<LearnerLessonCompletion>().CountAsync(), Is.Zero);
      }

      [Test]
      public async Task F08Sql_Deleting_a_lesson_cascades_only_its_completions()
      {
         await using var database = await CreateVerifiedDisposableDatabaseAsync("f08cascade");
         var (courseId, first, second) = await SeedProgressLessonsAsync(database);
         await using (var db = database.NewContext())
         {
            var repository = new LearnerCourseProgressRepository(db);
            await repository.CompleteLessonAsync("synthetic-learner", courseId, first);
            await repository.CompleteLessonAsync("other-learner", courseId, first);
            await repository.CompleteLessonAsync("synthetic-learner", courseId, second);
            Assert.That(await db.Set<LearnerLessonCompletion>().CountAsync(), Is.EqualTo(3));
         }

         await using (var db = database.NewContext())
            Assert.That(await db.Contents.Where(i => i.Id == first).ExecuteDeleteAsync(), Is.EqualTo(1));

         await using var read = database.NewContext();
         var remaining = await read.Set<LearnerLessonCompletion>().SingleAsync();
         Assert.That(remaining.LessonId, Is.EqualTo(second));
         Assert.That(remaining.LearnerId, Is.EqualTo("synthetic-learner"));
         var progress = new LearnerCourseProgressRepository(read);
         Assert.That(await progress.GetProgressAsync("synthetic-learner", courseId), Is.EqualTo(new CourseProgressSummary(1, 1)));
         Assert.That(await progress.GetProgressAsync("other-learner", courseId), Is.EqualTo(new CourseProgressSummary(0, 1)));
      }

      private static async Task<(Guid CourseId, int First, int Second)> SeedProgressLessonsAsync(DisposableSqlDatabase database)
      {
         await database.MigrateToAsync(ProgressMigrationId);
         var seeded = await SeedSyntheticCourseAndQuizzesAsync(database);
         await using var db = database.NewContext();
         var course = await db.Courses.Include(i => i.Sections).ThenInclude(i => i.Contents)
            .SingleAsync(i => i.Id == seeded.CourseId);
         var section = course.Sections.Single();
         var first = section.Contents.Single();
         var second = new CourseDocumentContent(0, "Second lesson", new Blob("https://example.invalid/second.pdf"));
         section.AddContent(second);
         course.Publish();
         await db.SaveChangesAsync();
         return (course.Id, first.Id, second.Id);
      }

      private sealed class ProgressWriteGate : SaveChangesInterceptor
      {
         private readonly TaskCompletionSource _bothReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
         private int _writers;

         public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
         {
            if (eventData.Context!.ChangeTracker.Entries<LearnerLessonCompletion>().Any(i => i.State == EntityState.Added))
            {
               if (Interlocked.Increment(ref _writers) == 2)
                  _bothReady.TrySetResult();
               await _bothReady.Task.WaitAsync(cancellationToken);
            }

            return result;
         }
      }
   }
}
