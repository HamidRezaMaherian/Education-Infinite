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
using Microsoft.EntityFrameworkCore.Diagnostics;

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

      [Test]
      public async Task R01_T01_Same_context_retry_with_separate_identical_instance_returns_AlreadyRecorded()
      {
         var attemptId = Guid.NewGuid();
         var firstInstance = Record(attemptId, "learner-1", 0, 1, 0);
         var separateIdenticalInstance = Record(attemptId, "learner-1", 0, 1, 0);

         await using var db = NewContext();
         var repository = new CourseQuizAttemptResultRepository(db);

         var first = await repository.SaveAsync(firstInstance);
         var retry = await repository.SaveAsync(separateIdenticalInstance);
         var count = await CountAttempts();

         Assert.Multiple(() =>
         {
            Assert.That(separateIdenticalInstance, Is.Not.SameAs(firstInstance));
            Assert.That(first.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
            Assert.That(retry.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.AlreadyRecorded));
            Assert.That(retry.Result, Is.Not.Null);
            Assert.That(retry.Result!.IsSameOutcomeAs(firstInstance), Is.True);
            Assert.That(count, Is.EqualTo(1));
         });
      }

      [Test]
      public async Task R01_T02_Same_context_retry_with_different_scoring_counts_returns_Conflict()
      {
         var attemptId = Guid.NewGuid();
         var original = Record(attemptId, "learner-1", 0, 1, 0);
         var differentCounts = Record(attemptId, "learner-1", 0, 1, 2);

         await using var db = NewContext();
         var repository = new CourseQuizAttemptResultRepository(db);

         var first = await repository.SaveAsync(original);
         var conflict = await repository.SaveAsync(differentCounts);
         var stored = await GetInFreshContext(attemptId, "learner-1");
         var count = await CountAttempts();

         Assert.Multiple(() =>
         {
            Assert.That(first.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
            Assert.That(conflict.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Conflict));
            Assert.That(conflict.Result, Is.Null);
            Assert.That(stored, Is.Not.Null);
            Assert.That(stored!.IsSameOutcomeAs(original), Is.True);
            Assert.That(stored.CorrectAnswerCount, Is.EqualTo(2));
            Assert.That(stored.Score.Score, Is.EqualTo(66.67m));
            Assert.That(count, Is.EqualTo(1));
         });
      }

      [Test]
      public async Task R01_T03_Same_context_retry_with_different_learner_subject_returns_Conflict()
      {
         var attemptId = Guid.NewGuid();
         var original = Record(attemptId, "learner-1", 0, 1, 0);
         var differentLearner = Record(attemptId, "learner-2", 0, 1, 0);
         var caseVariantLearner = Record(attemptId, "LEARNER-1", 0, 1, 0);

         await using var db = NewContext();
         var repository = new CourseQuizAttemptResultRepository(db);

         var first = await repository.SaveAsync(original);
         var otherConflict = await repository.SaveAsync(differentLearner);
         var caseConflict = await repository.SaveAsync(caseVariantLearner);
         var storedForOwner = await GetInFreshContext(attemptId, "learner-1");
         var probedByOther = await GetInFreshContext(attemptId, "learner-2");
         var probedByCaseVariant = await GetInFreshContext(attemptId, "LEARNER-1");
         var count = await CountAttempts();

         Assert.Multiple(() =>
         {
            Assert.That(first.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
            Assert.That(otherConflict.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Conflict));
            Assert.That(otherConflict.Result, Is.Null);
            Assert.That(caseConflict.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Conflict));
            Assert.That(caseConflict.Result, Is.Null);
            Assert.That(storedForOwner!.IsSameOutcomeAs(original), Is.True);
            Assert.That(probedByOther, Is.Null);
            Assert.That(probedByCaseVariant, Is.Null);
            Assert.That(count, Is.EqualTo(1));
         });
      }

      [Test]
      public async Task R01_T04_Same_context_retry_with_original_instance_returns_AlreadyRecorded()
      {
         var attemptId = Guid.NewGuid();
         var original = Record(attemptId, "learner-1", 0, 1, 0);

         await using var db = NewContext();
         var repository = new CourseQuizAttemptResultRepository(db);

         var first = await repository.SaveAsync(original);
         var retry = await repository.SaveAsync(original);
         var count = await CountAttempts();

         Assert.Multiple(() =>
         {
            Assert.That(first.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
            Assert.That(retry.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.AlreadyRecorded));
            Assert.That(retry.Result, Is.Not.Null);
            Assert.That(retry.Result!.IsSameOutcomeAs(original), Is.True);
            Assert.That(count, Is.EqualTo(1));
         });
      }

      [Test]
      public async Task R01_T05_Same_context_remains_usable_preserves_unrelated_changes_and_propagates_unrelated_db_errors()
      {
         var firstAttemptId = Guid.NewGuid();
         var secondAttemptId = Guid.NewGuid();
         var original = Record(firstAttemptId, "learner-1", 0, 1, 0);
         var unrelatedCategory = new CourseCategory(Guid.NewGuid(), "Unrelated tracked category", null);

         await using (var db = NewContext())
         {
            var repository = new CourseQuizAttemptResultRepository(db);
            Assert.That((await repository.SaveAsync(original)).Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));

            // Stage an unrelated tracked change on the same DbContext before exercising retry paths.
            db.Categories.Add(unrelatedCategory);

            var identicalRetry = await repository.SaveAsync(Record(firstAttemptId, "learner-1", 0, 1, 0));
            var conflictingScore = await repository.SaveAsync(Record(firstAttemptId, "learner-1", 1, 0, 0));
            var conflictingLearner = await repository.SaveAsync(Record(firstAttemptId, "learner-2", 0, 1, 0));
            var sameInstanceRetry = await repository.SaveAsync(original);

            Assert.That(db.Entry(unrelatedCategory).State, Is.EqualTo(EntityState.Added));

            var subsequent = await repository.SaveAsync(Record(secondAttemptId, "learner-1", 0, 1, 2));

            Assert.Multiple(() =>
            {
               Assert.That(identicalRetry.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.AlreadyRecorded));
               Assert.That(conflictingScore.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Conflict));
               Assert.That(conflictingLearner.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Conflict));
               Assert.That(sameInstanceRetry.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.AlreadyRecorded));
               Assert.That(subsequent.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
               Assert.That(db.Entry(unrelatedCategory).State, Is.EqualTo(EntityState.Unchanged));
            });
         }

         // Also verify unrelated database failures (read-only write failure or unrelated entity FK failure) are not classified as AlreadyRecorded.
         var readOnlyOptions = new DbContextOptionsBuilder<CourseAppDbContext>()
            .UseSqlite(new SqliteConnectionStringBuilder
            {
               DataSource = databasePath,
               Mode = SqliteOpenMode.ReadOnly,
               Pooling = false
            }.ToString())
            .Options;
         await using (var readOnlyDb = new CourseAppDbContext(readOnlyOptions))
         {
            var repository = new CourseQuizAttemptResultRepository(readOnlyDb);
            var readOnlyError = Assert.ThrowsAsync<DbUpdateException>(() =>
               repository.SaveAsync(Record(firstAttemptId, "learner-1", 0, 1, 0)));
            Assert.That(readOnlyError!.InnerException!.Message, Does.Contain("readonly"));
         }

         await using (var dbWithBrokenPendingEntity = NewContext())
         {
            dbWithBrokenPendingEntity.Comments.Add(new CourseComment(Guid.NewGuid(), "learner", "Title", "Body", null));
            var repository = new CourseQuizAttemptResultRepository(dbWithBrokenPendingEntity);

            var fkError = Assert.ThrowsAsync<DbUpdateException>(() =>
               repository.SaveAsync(Record(firstAttemptId, "learner-1", 0, 1, 0)));
            Assert.That(fkError!.InnerException!.Message, Does.Contain("FOREIGN KEY constraint failed"));
         }

         await using var verifyDb = NewContext();
         var firstStored = await new CourseQuizAttemptResultRepository(verifyDb).GetAsync(firstAttemptId, "learner-1");
         var secondStored = await new CourseQuizAttemptResultRepository(verifyDb).GetAsync(secondAttemptId, "learner-1");
         var savedCategoryExists = await verifyDb.Categories.AnyAsync(i => i.Id == unrelatedCategory.Id);
         var totalAttempts = await verifyDb.QuizAttemptResults.CountAsync();

         Assert.Multiple(() =>
         {
            Assert.That(totalAttempts, Is.EqualTo(2));
            Assert.That(firstStored!.IsSameOutcomeAs(original), Is.True);
            Assert.That(secondStored!.CorrectAnswerCount, Is.EqualTo(3));
            Assert.That(savedCategoryExists, Is.True);
         });
      }

      [Test]
      public async Task R02_T01_Exact_learner_subject_returns_the_correct_result()
      {
         var attemptId = Guid.NewGuid();
         var exactOwner = "Learner_Sub-Exact.01";
         var expected = Record(attemptId, exactOwner, 0, 1, 0);
         await SaveInFreshContext(expected);

         var loaded = await GetInFreshContext(attemptId, exactOwner);

         Assert.Multiple(() =>
         {
            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded!.LearnerSubject, Is.EqualTo(exactOwner));
            Assert.That(loaded.IsSameOutcomeAs(expected), Is.True);
         });
      }

      [Test]
      public async Task R02_T02_Case_only_learner_subject_difference_returns_null()
      {
         var attemptId = Guid.NewGuid();
         await SaveInFreshContext(Record(attemptId, "Learner-CaseSensitive-01", 0, 1, 0));

         var lower = await GetInFreshContext(attemptId, "learner-casesensitive-01");
         var upper = await GetInFreshContext(attemptId, "LEARNER-CASESENSITIVE-01");
         var swapped = await GetInFreshContext(attemptId, "lEARNER-cASEsENSITIVE-01");

         Assert.Multiple(() =>
         {
            Assert.That(lower, Is.Null);
            Assert.That(upper, Is.Null);
            Assert.That(swapped, Is.Null);
         });
      }

      [Test]
      public async Task R02_T03_Different_learner_identity_returns_null()
      {
         var attemptId = Guid.NewGuid();
         await SaveInFreshContext(Record(attemptId, "learner-1", 0, 1, 0));

         var different = await GetInFreshContext(attemptId, "learner-2");
         var prefix = await GetInFreshContext(attemptId, "learner");
         var suffix = await GetInFreshContext(attemptId, "learner-10");

         Assert.Multiple(() =>
         {
            Assert.That(different, Is.Null);
            Assert.That(prefix, Is.Null);
            Assert.That(suffix, Is.Null);
         });
      }

      [Test]
      public async Task R02_T04_Whitespace_or_non_identical_learner_identity_cannot_retrieve_result()
      {
         var standardAttemptId = Guid.NewGuid();
         var leadingSpaceAttemptId = Guid.NewGuid();
         await SaveInFreshContext(Record(standardAttemptId, "learner-1", 0, 1, 0));
         await SaveInFreshContext(Record(leadingSpaceAttemptId, " learner-leading", 0, 1, 2));

         var trailingSpace = await GetInFreshContext(standardAttemptId, "learner-1 ");
         var leadingSpace = await GetInFreshContext(standardAttemptId, " learner-1");
         var surroundingSpaces = await GetInFreshContext(standardAttemptId, " learner-1 ");
         var tabSuffix = await GetInFreshContext(standardAttemptId, "learner-1\t");
         var empty = await GetInFreshContext(standardAttemptId, "");
         var whitespaceOnly = await GetInFreshContext(standardAttemptId, "   ");
         var trimmedProbeOfLeadingSpaceOwner = await GetInFreshContext(leadingSpaceAttemptId, "learner-leading");
         var exactLeadingSpaceOwner = await GetInFreshContext(leadingSpaceAttemptId, " learner-leading");

         Assert.Multiple(() =>
         {
            Assert.That(trailingSpace, Is.Null);
            Assert.That(leadingSpace, Is.Null);
            Assert.That(surroundingSpaces, Is.Null);
            Assert.That(tabSuffix, Is.Null);
            Assert.That(empty, Is.Null);
            Assert.That(whitespaceOnly, Is.Null);
            Assert.That(trimmedProbeOfLeadingSpaceOwner, Is.Null);
            Assert.That(exactLeadingSpaceOwner, Is.Not.Null);
            Assert.That(exactLeadingSpaceOwner!.LearnerSubject, Is.EqualTo(" learner-leading"));
         });
      }

      [Test]
      public async Task R02_T05_Ownership_check_enforces_ordinal_match_under_simulated_case_and_padding_insensitive_db_collation()
      {
         // Simulated SQL Server CI + ANSI trailing-space-insensitive comparison in an isolated disposable SQLite database.
         await using var connection = new SqliteConnection("Data Source=:memory:");
         await connection.OpenAsync();
         connection.CreateCollation(
            "SQL_SERVER_CI_RTRIM_SIM",
            (left, right) => string.Compare(left.TrimEnd(' '), right.TrimEnd(' '), StringComparison.OrdinalIgnoreCase));

         var simulatedOptions = new DbContextOptionsBuilder<CourseAppDbContext>().UseSqlite(connection).Options;
         CourseQuiz simulatedQuiz;

         await using (var setupDb = new CourseAppDbContext(simulatedOptions))
         {
            await setupDb.Database.EnsureCreatedAsync();

            using (var readDdl = connection.CreateCommand())
            {
               readDdl.CommandText = "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'QuizAttemptResults'";
               var tableSql = (string)(await readDdl.ExecuteScalarAsync())!;
               var collatedSql = tableSql.Replace(
                  "\"LearnerSubject\" TEXT NOT NULL",
                  "\"LearnerSubject\" TEXT NOT NULL COLLATE SQL_SERVER_CI_RTRIM_SIM",
                  StringComparison.Ordinal);
               Assert.That(collatedSql, Does.Contain("COLLATE SQL_SERVER_CI_RTRIM_SIM"));

               using var rebuild = connection.CreateCommand();
               rebuild.CommandText = $"DROP TABLE \"QuizAttemptResults\"; {collatedSql};";
               await rebuild.ExecuteNonQueryAsync();
            }

            var category = new CourseCategory(Guid.NewGuid(), "Collation category", null);
            var draft = CourseDefinition.CreateDraft(new CourseDraftDetails("Draft", "Summary", "Description", 0,
               new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
               category.Id, SkillLevel.BEGINNER), "synthetic-instructor");
            draft.EditDraft(null, new CourseDraftSectionEdit(null, "Practice", Quiz: new CourseQuiz("Quiz", new[]
            {
               new CourseQuizQuestion("First?", new[] { "A", "B" }, 0),
               new CourseQuizQuestion("Second?", new[] { "A", "B" }, 1)
            })));
            setupDb.Categories.Add(category);
            setupDb.Courses.Add(draft);
            await setupDb.SaveChangesAsync();
            simulatedQuiz = draft.Sections.Single().Quizzes.Single();
         }

         var attemptId = Guid.NewGuid();
         var storedOwner = "Learner-Alpha";
         var attempt = CourseQuizAttemptResult.Record(attemptId, simulatedQuiz, storedOwner, new[] { 0, 1 }, AttemptedAt);

         await using (var writeDb = new CourseAppDbContext(simulatedOptions))
         {
            var saved = await new CourseQuizAttemptResultRepository(writeDb).SaveAsync(attempt);
            Assert.That(saved.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
         }

         await using var readDb = new CourseAppDbContext(simulatedOptions);
         var sqlCaseInsensitiveMatch = await readDb.QuizAttemptResults.AsNoTracking()
            .SingleOrDefaultAsync(i => i.AttemptId == attemptId && i.LearnerSubject == "learner-alpha");
         var sqlTrailingSpaceMatch = await readDb.QuizAttemptResults.AsNoTracking()
            .SingleOrDefaultAsync(i => i.AttemptId == attemptId && i.LearnerSubject == "Learner-Alpha   ");

         var repository = new CourseQuizAttemptResultRepository(readDb);
         var repoCaseMismatch = await repository.GetAsync(attemptId, "learner-alpha");
         var repoUpperMismatch = await repository.GetAsync(attemptId, "LEARNER-ALPHA");
         var repoTrailingSpaceMismatch = await repository.GetAsync(attemptId, "Learner-Alpha   ");
         var repoExactMatch = await repository.GetAsync(attemptId, storedOwner);

         Assert.Multiple(() =>
         {
            // Confirms the simulated database collation itself treats case and trailing-space variants as equal in SQL.
            Assert.That(sqlCaseInsensitiveMatch, Is.Not.Null);
            Assert.That(sqlTrailingSpaceMatch, Is.Not.Null);

            // Confirms the repository still enforces exact ordinal ownership.
            Assert.That(repoCaseMismatch, Is.Null);
            Assert.That(repoUpperMismatch, Is.Null);
            Assert.That(repoTrailingSpaceMismatch, Is.Null);
            Assert.That(repoExactMatch, Is.Not.Null);
            Assert.That(repoExactMatch!.LearnerSubject, Is.EqualTo(storedOwner));
         });
      }

      [Test]
      public async Task R02_T06_Conflicting_save_by_another_learner_does_not_disclose_original_result()
      {
         var attemptId = Guid.NewGuid();
         var original = Record(attemptId, "Learner-Owner", 0, 1, 0);
         await SaveInFreshContext(original);

         var crossContextOther = await SaveInFreshContext(Record(attemptId, "Learner-Intruder", 0, 1, 0));
         var crossContextCaseVariant = await SaveInFreshContext(Record(attemptId, "learner-owner", 0, 1, 0));

         await using var sameDb = NewContext();
         var sameRepo = new CourseQuizAttemptResultRepository(sameDb);
         var trackedAttemptId = Guid.NewGuid();
         await sameRepo.SaveAsync(Record(trackedAttemptId, "Learner-Owner", 0, 1, 0));
         var sameContextOther = await sameRepo.SaveAsync(Record(trackedAttemptId, "Learner-Intruder", 0, 1, 0));
         var sameContextCaseVariant = await sameRepo.SaveAsync(Record(trackedAttemptId, "learner-owner", 0, 1, 0));

         var intruderReadFirst = await GetInFreshContext(attemptId, "Learner-Intruder");
         var caseVariantReadFirst = await GetInFreshContext(attemptId, "learner-owner");
         var ownerReadFirst = await GetInFreshContext(attemptId, "Learner-Owner");

         Assert.Multiple(() =>
         {
            foreach (var conflict in new[] { crossContextOther, crossContextCaseVariant, sameContextOther, sameContextCaseVariant })
            {
               Assert.That(conflict.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Conflict));
               Assert.That(conflict.Result, Is.Null);
            }
            Assert.That(intruderReadFirst, Is.Null);
            Assert.That(caseVariantReadFirst, Is.Null);
            Assert.That(ownerReadFirst, Is.Not.Null);
            Assert.That(ownerReadFirst!.IsSameOutcomeAs(original), Is.True);
         });
      }

      [TestCase(false)]
      [TestCase(true)]
      public async Task R03_T01_Unrelated_DbUpdateException_wrapping_TimeoutException_propagates_on_identical_retry(bool includeEntries)
      {
         var attemptId = Guid.NewGuid();
         var original = Record(attemptId, "learner-1", 0, 1, 0);
         Assert.That((await SaveInFreshContext(original)).Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));

         await using var faultedDb = NewContextWithInterceptor(new TimeoutDbUpdateExceptionSaveChangesInterceptor(includeEntries));
         var repository = new CourseQuizAttemptResultRepository(faultedDb);

         var thrown = Assert.ThrowsAsync<DbUpdateException>(() =>
            repository.SaveAsync(Record(attemptId, "learner-1", 0, 1, 0)));

         var stored = await GetInFreshContext(attemptId, "learner-1");
         var count = await CountAttempts();

         Assert.Multiple(() =>
         {
            Assert.That(thrown, Is.Not.Null);
            Assert.That(thrown!.InnerException, Is.TypeOf<TimeoutException>());
            Assert.That(faultedDb.ChangeTracker.Entries<CourseQuizAttemptResult>(), Is.Empty);
            Assert.That(stored, Is.Not.Null);
            Assert.That(stored!.IsSameOutcomeAs(original), Is.True);
            Assert.That(count, Is.EqualTo(1));
         });
      }

      [TestCase(false)]
      [TestCase(true)]
      public async Task R03_T02_Unrelated_DbUpdateException_wrapping_TimeoutException_propagates_on_conflicting_retries(bool includeEntries)
      {
         var attemptId = Guid.NewGuid();
         var original = Record(attemptId, "learner-1", 0, 1, 0);
         Assert.That((await SaveInFreshContext(original)).Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));

         await using var scoreConflictDb = NewContextWithInterceptor(new TimeoutDbUpdateExceptionSaveChangesInterceptor(includeEntries));
         var scoreConflictThrown = Assert.ThrowsAsync<DbUpdateException>(() =>
            new CourseQuizAttemptResultRepository(scoreConflictDb).SaveAsync(Record(attemptId, "learner-1", 1, 0, 0)));

         await using var learnerConflictDb = NewContextWithInterceptor(new TimeoutDbUpdateExceptionSaveChangesInterceptor(includeEntries));
         var learnerConflictThrown = Assert.ThrowsAsync<DbUpdateException>(() =>
            new CourseQuizAttemptResultRepository(learnerConflictDb).SaveAsync(Record(attemptId, "learner-2", 0, 1, 2)));

         var stored = await GetInFreshContext(attemptId, "learner-1");
         var count = await CountAttempts();

         Assert.Multiple(() =>
         {
            Assert.That(scoreConflictThrown, Is.Not.Null);
            Assert.That(scoreConflictThrown!.InnerException, Is.TypeOf<TimeoutException>());
            Assert.That(scoreConflictDb.ChangeTracker.Entries<CourseQuizAttemptResult>(), Is.Empty);
            Assert.That(learnerConflictThrown, Is.Not.Null);
            Assert.That(learnerConflictThrown!.InnerException, Is.TypeOf<TimeoutException>());
            Assert.That(learnerConflictDb.ChangeTracker.Entries<CourseQuizAttemptResult>(), Is.Empty);
            Assert.That(stored, Is.Not.Null);
            Assert.That(stored!.IsSameOutcomeAs(original), Is.True);
            Assert.That(count, Is.EqualTo(1));
         });
      }

      private CourseAppDbContext NewContextWithInterceptor(ISaveChangesInterceptor interceptor) =>
         new(new DbContextOptionsBuilder<CourseAppDbContext>()
            .UseSqlite(new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString())
            .AddInterceptors(interceptor)
            .Options);

      [Test]
      public async Task R03_T03_Unrelated_DbUpdateException_wrapping_TimeoutException_propagates_even_when_quiz_disappears_concurrently()
      {
         var interceptor = new QuizDeletingTimeoutSaveChangesInterceptor(databasePath, quiz.Id);
         await using var faultedDb = NewContextWithInterceptor(interceptor);
         var repository = new CourseQuizAttemptResultRepository(faultedDb);

         var thrown = Assert.ThrowsAsync<DbUpdateException>(() =>
            repository.SaveAsync(Record(Guid.NewGuid(), "learner-1", 0, 1, 0)));

         Assert.Multiple(() =>
         {
            Assert.That(thrown, Is.Not.Null);
            Assert.That(thrown!.InnerException, Is.TypeOf<TimeoutException>());
            Assert.That(faultedDb.ChangeTracker.Entries<CourseQuizAttemptResult>(), Is.Empty);
         });
      }

      private sealed class TimeoutDbUpdateExceptionSaveChangesInterceptor(bool includeEntries) : SaveChangesInterceptor
      {
         private DbUpdateException CreateFailure(DbContextEventData eventData)
         {
            var inner = new TimeoutException("Simulated timeout during SaveChanges.");
            return includeEntries && eventData.Context is not null
               ? new DbUpdateException("Simulated SaveChanges failure.", inner, eventData.Context.ChangeTracker.Entries().ToList())
               : new DbUpdateException("Simulated SaveChanges failure.", inner);
         }

         public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result) =>
            throw CreateFailure(eventData);

         public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromException<InterceptionResult<int>>(CreateFailure(eventData));
      }

      private sealed class QuizDeletingTimeoutSaveChangesInterceptor(string dbPath, int targetQuizId) : SaveChangesInterceptor
      {
         public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
         {
            await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath, Pooling = false }.ToString());
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Quizzes WHERE Id = $id";
            command.Parameters.AddWithValue("$id", targetQuizId);
            await command.ExecuteNonQueryAsync(cancellationToken);

            throw new DbUpdateException(
               "Simulated SaveChanges failure after concurrent quiz deletion.",
               new TimeoutException("Simulated timeout during SaveChanges."),
               eventData.Context!.ChangeTracker.Entries().ToList());
         }
      }
   }
}
