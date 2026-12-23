using System.Text.Json;
using Edu_Infinit.Course.Core.Aggregates.Category;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Interfaces;
using Edu_Infinite.Course.Infrastructure.Commands;
using Edu_Infinite.Course.Infrastructure.Database;
using Edu_Infinite.Course.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Course.Infrastructure.Tests
{
   /// <summary>
   /// Every test uses its own disposable SQLite file so that each EF context opens an independent connection.
   /// </summary>
   public class CourseQuizAttemptResultPersistenceTests
   {
      private static readonly DateTime AttemptedAt = new DateTime(2026, 12, 23, 10, 15, 30, DateTimeKind.Utc).AddTicks(1234567);
      private string databasePath = null!;
      private DbContextOptions<CourseAppDbContext> options = null!;
      private Guid draftId;
      private int sectionId;
      private CourseQuiz quiz = null!;

      [SetUp]
      public async Task SetUp()
      {
         databasePath = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"quiz-attempts-{Guid.NewGuid():N}.db");
         options = new DbContextOptionsBuilder<CourseAppDbContext>()
            .UseSqlite(new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString())
            .Options;

         await using var db = NewContext();
         await db.Database.EnsureCreatedAsync();
         var category = new CourseCategory(Guid.NewGuid(), "Sample category", null);
         var draft = CourseDefinition.CreateDraft(new CourseDraftDetails("Draft", "Summary", "Description", 0,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            category.Id, SkillLevel.BEGINNER), "synthetic-instructor");
         draft.EditDraft(null, new CourseDraftSectionEdit(null, "Practice", Quiz: new CourseQuiz("Quiz", new[]
         {
            new CourseQuizQuestion("First?", new[] { "A", "B" }, 0),
            new CourseQuizQuestion("Second?", new[] { "A", "B" }, 1),
            new CourseQuizQuestion("Third?", new[] { "A", "B", "SecretAnswer" }, 2)
         })));
         db.Categories.Add(category);
         db.Courses.Add(draft);
         await db.SaveChangesAsync();

         draftId = draft.Id;
         sectionId = draft.Sections.Single().Id;
         quiz = draft.Sections.Single().Quizzes.Single();
      }

      [TearDown]
      public void TearDown()
      {
         SqliteConnection.ClearAllPools();
         if (File.Exists(databasePath))
            File.Delete(databasePath);
      }

      private CourseAppDbContext NewContext() => new(options);

      private async Task<CourseQuizAttemptSaveOutcome> SaveInFreshContext(CourseQuizAttemptResult result)
      {
         await using var db = NewContext();
         return await new CourseQuizAttemptResultRepository(db).SaveAsync(result);
      }

      private async Task<CourseQuizAttemptResult?> GetInFreshContext(Guid attemptId, string learnerSubject)
      {
         await using var db = NewContext();
         return await new CourseQuizAttemptResultRepository(db).GetAsync(attemptId, learnerSubject);
      }

      private async Task<int> CountAttempts()
      {
         await using var db = NewContext();
         return await db.QuizAttemptResults.CountAsync();
      }

      private CourseQuizAttemptResult Record(Guid attemptId, string learner, params int[] answers) =>
         CourseQuizAttemptResult.Record(attemptId, quiz, learner, answers, AttemptedAt);

      [Test]
      public async Task AC01_AC02_AC03_Saved_attempt_round_trips_through_a_fresh_context()
      {
         var attemptId = Guid.NewGuid();
         var original = Record(attemptId, "learner-1", 0, 1, 0);

         var outcome = await SaveInFreshContext(original);
         var loaded = await GetInFreshContext(attemptId, "learner-1");

         Assert.Multiple(() =>
         {
            Assert.That(outcome.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded!.AttemptId, Is.EqualTo(attemptId));
            Assert.That(loaded.QuizId, Is.EqualTo(quiz.Id));
            Assert.That(loaded.LearnerSubject, Is.EqualTo("learner-1"));
            Assert.That(loaded.AttemptedAtUtc, Is.EqualTo(AttemptedAt));
            Assert.That(loaded.AttemptedAtUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(loaded.Score, Is.EqualTo(original.Score));
            Assert.That(loaded.Score, Is.EqualTo(new CourseQuizScore(3, 2)));
            Assert.That(loaded.Score.Score, Is.EqualTo(66.67m));
            Assert.That(loaded.IsSameOutcomeAs(original), Is.True);
         });
      }

      [Test]
      public async Task AC04_Database_rejects_invalid_count_combinations_and_empty_subjects()
      {
         await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString());
         await connection.OpenAsync();

         int Insert(string learner, int total, int correct)
         {
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO QuizAttemptResults (AttemptId, QuizId, LearnerSubject, TotalQuestionCount, CorrectAnswerCount, AttemptedAtUtc) " +
               "VALUES ($id, $quiz, $learner, $total, $correct, '2026-12-23 10:15:30')";
            command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString().ToUpperInvariant());
            command.Parameters.AddWithValue("$quiz", quiz.Id);
            command.Parameters.AddWithValue("$learner", learner);
            command.Parameters.AddWithValue("$total", total);
            command.Parameters.AddWithValue("$correct", correct);
            return command.ExecuteNonQuery();
         }

         Assert.Multiple(() =>
         {
            Assert.That(Assert.Throws<SqliteException>(() => Insert("learner", 0, 0))!.Message, Does.Contain("CK_QuizAttemptResults_Counts"));
            Assert.That(Assert.Throws<SqliteException>(() => Insert("learner", 3, -1))!.Message, Does.Contain("CK_QuizAttemptResults_Counts"));
            Assert.That(Assert.Throws<SqliteException>(() => Insert("learner", 3, 4))!.Message, Does.Contain("CK_QuizAttemptResults_Counts"));
            Assert.That(Assert.Throws<SqliteException>(() => Insert("", 3, 1))!.Message, Does.Contain("CK_QuizAttemptResults_LearnerSubject"));
         });
         Assert.That(await CountAttempts(), Is.Zero);
      }

      [Test]
      public async Task AC05_Attempt_for_a_nonexistent_quiz_is_rejected()
      {
         var missingQuiz = new CourseQuiz("Missing", new[] { new CourseQuizQuestion("Q?", new[] { "A", "B" }, 0) }) { Id = quiz.Id + 1000 };
         var result = CourseQuizAttemptResult.Record(Guid.NewGuid(), missingQuiz, "learner-1", new[] { 0 }, AttemptedAt);

         var outcome = await SaveInFreshContext(result);

         await using var db = NewContext();
         db.QuizAttemptResults.Add(CourseQuizAttemptResult.Record(Guid.NewGuid(), missingQuiz, "learner-1", new[] { 0 }, AttemptedAt));
         var foreignKeyFailure = Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

         var count = await CountAttempts();

         Assert.Multiple(() =>
         {
            Assert.That(outcome.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.QuizNotFound));
            Assert.That(outcome.Result, Is.Null);
            Assert.That(foreignKeyFailure!.InnerException!.Message, Does.Contain("FOREIGN KEY constraint failed"));
            Assert.That(count, Is.Zero);
         });
      }

      [Test]
      public async Task AC06_Identical_retry_stores_exactly_one_attempt()
      {
         var attemptId = Guid.NewGuid();

         var first = await SaveInFreshContext(Record(attemptId, "learner-1", 0, 1, 0));
         var retry = await SaveInFreshContext(Record(attemptId, "learner-1", 0, 1, 0));

         var count = await CountAttempts();

         Assert.Multiple(() =>
         {
            Assert.That(first.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
            Assert.That(retry.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.AlreadyRecorded));
            Assert.That(retry.Result!.IsSameOutcomeAs(first.Result!), Is.True);
            Assert.That(count, Is.EqualTo(1));
         });
      }

      [Test]
      public async Task AC07_Conflicting_retries_neither_overwrite_nor_disclose_the_original()
      {
         var attemptId = Guid.NewGuid();
         var original = Record(attemptId, "learner-1", 0, 1, 0);
         await SaveInFreshContext(original);

         var otherLearner = await SaveInFreshContext(Record(attemptId, "learner-2", 0, 1, 2));
         var differentScore = await SaveInFreshContext(Record(attemptId, "learner-1", 1, 0, 0));
         var differentTime = await SaveInFreshContext(
            CourseQuizAttemptResult.Record(attemptId, quiz, "learner-1", new[] { 0, 1, 0 }, AttemptedAt.AddMinutes(1)));

         var stored = await GetInFreshContext(attemptId, "learner-1");
         var probedByOtherLearner = await GetInFreshContext(attemptId, "learner-2");

         var count = await CountAttempts();

         Assert.Multiple(() =>
         {
            foreach (var conflict in new[] { otherLearner, differentScore, differentTime })
            {
               Assert.That(conflict.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Conflict));
               Assert.That(conflict.Result, Is.Null);
            }
            Assert.That(stored!.IsSameOutcomeAs(original), Is.True);
            Assert.That(stored.Score, Is.EqualTo(new CourseQuizScore(3, 2)));
            Assert.That(probedByOtherLearner, Is.Null);
            Assert.That(count, Is.EqualTo(1));
         });
      }

      [Test]
      public async Task AC08_Distinct_attempt_ids_persist_independently_without_an_attempt_limit()
      {
         var attempts = Enumerable.Range(0, 5).Select(i => Record(Guid.NewGuid(), "learner-1", i % 2, 1, 2)).ToArray();

         var outcomes = new List<CourseQuizAttemptSaveOutcome>();
         foreach (var attempt in attempts)
            outcomes.Add(await SaveInFreshContext(attempt));

         Assert.That(outcomes.Select(i => i.Status), Is.All.EqualTo(CourseQuizAttemptSaveStatus.Created));
         Assert.That(await CountAttempts(), Is.EqualTo(5));
         foreach (var attempt in attempts)
            Assert.That((await GetInFreshContext(attempt.AttemptId, "learner-1"))!.IsSameOutcomeAs(attempt), Is.True);
      }

      [Test]
      public async Task AC09_Stored_result_is_unchanged_after_the_quiz_definition_is_edited()
      {
         var attemptId = Guid.NewGuid();
         await SaveInFreshContext(Record(attemptId, "learner-1", 0, 1, 0));

         await using (var db = NewContext())
         {
            var handler = new CourseDraftCommandHandler(new CourseRepository(db));
            var edited = await handler.Handle(new EditCourseDraft(draftId, Section: new CourseDraftSectionEdit(sectionId, "Practice",
               Quiz: new CourseQuiz("Rewritten quiz", new[] { new CourseQuizQuestion("Only?", new[] { "X", "Y" }, 1) }) { Id = quiz.Id })),
               CancellationToken.None);
            Assert.That(edited, Is.True);
         }

         await using (var db = NewContext())
         {
            var editedQuiz = await db.Set<CourseQuiz>().AsNoTracking().SingleAsync(i => i.Id == quiz.Id);
            var stored = await new CourseQuizAttemptResultRepository(db).GetAsync(attemptId, "learner-1");

            Assert.Multiple(() =>
            {
               Assert.That(editedQuiz.Title, Is.EqualTo("Rewritten quiz"));
               Assert.That(editedQuiz.Questions, Has.Count.EqualTo(1));
               Assert.That(stored!.QuizId, Is.EqualTo(quiz.Id));
               Assert.That(stored.TotalQuestionCount, Is.EqualTo(3));
               Assert.That(stored.CorrectAnswerCount, Is.EqualTo(2));
               Assert.That(stored.Score, Is.EqualTo(new CourseQuizScore(3, 2)));
               Assert.That(stored.Score.Score, Is.EqualTo(66.67m));
            });
         }
      }

      [Test]
      public async Task AC10_Returned_result_contains_no_answer_keys_or_question_content()
      {
         var attemptId = Guid.NewGuid();
         await SaveInFreshContext(Record(attemptId, "learner-1", 0, 1, 0));

         var loaded = await GetInFreshContext(attemptId, "learner-1");
         var json = JsonSerializer.Serialize(loaded);

         Assert.Multiple(() =>
         {
            Assert.That(json, Does.Not.Contain("CorrectOptionIndex"));
            Assert.That(json, Does.Not.Contain("Options"));
            Assert.That(json, Does.Not.Contain("Questions"));
            Assert.That(json, Does.Not.Contain("SecretAnswer"));
            Assert.That(json, Does.Not.Contain("Third?"));
            Assert.That(typeof(CourseQuizAttemptResult).GetProperties().Select(i => i.PropertyType),
               Has.None.EqualTo(typeof(CourseQuiz)).And.None.EqualTo(typeof(CourseQuizQuestion)));
         });
      }

      [Test]
      public async Task AC11_Database_enforces_attempt_uniqueness_across_independent_contexts()
      {
         var attemptId = Guid.NewGuid();
         await using var first = NewContext();
         await using var second = NewContext();
         first.QuizAttemptResults.Add(Record(attemptId, "learner-1", 0, 1, 0));
         second.QuizAttemptResults.Add(Record(attemptId, "learner-2", 0, 1, 2));

         await first.SaveChangesAsync();
         var duplicate = Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync());

         Assert.That(duplicate!.InnerException, Is.InstanceOf<SqliteException>());
         Assert.That(duplicate.InnerException!.Message, Does.Contain("UNIQUE constraint failed: QuizAttemptResults.AttemptId"));
         Assert.That((await GetInFreshContext(attemptId, "learner-1"))!.CorrectAnswerCount, Is.EqualTo(2));
         Assert.That(await CountAttempts(), Is.EqualTo(1));
      }

      [Test]
      public async Task AC11_Concurrent_repository_saves_resolve_through_the_database_constraint()
      {
         var attemptId = Guid.NewGuid();

         var identical = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => Task.Run(() => SaveInFreshContext(Record(attemptId, "learner-1", 0, 1, 0)))));
         var conflicting = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(i => Task.Run(() => SaveInFreshContext(Record(attemptId, $"other-{i}", 1, 0, 0)))));

         var stored = await GetInFreshContext(attemptId, "learner-1");
         var count = await CountAttempts();

         Assert.Multiple(() =>
         {
            Assert.That(identical.Count(i => i.Status == CourseQuizAttemptSaveStatus.Created), Is.EqualTo(1));
            Assert.That(identical.Count(i => i.Status == CourseQuizAttemptSaveStatus.AlreadyRecorded), Is.EqualTo(5));
            Assert.That(conflicting.Select(i => i.Status), Is.All.EqualTo(CourseQuizAttemptSaveStatus.Conflict));
            Assert.That(conflicting.Select(i => i.Result), Is.All.EqualTo(null));
            Assert.That(stored!.Score, Is.EqualTo(new CourseQuizScore(3, 2)));
            Assert.That(count, Is.EqualTo(1));
         });
      }
   }
}
