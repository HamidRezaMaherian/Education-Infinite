using System.Diagnostics;
using System.Security.Principal;
using Edu_Infinit.Course.Core.Aggregates.Category;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Interfaces;
using Edu_Infinite.Course.Infrastructure.Database;
using Edu_Infinite.Course.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel.ValueObjects;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Course.Infrastructure.Tests
{
   /// <summary>
   /// Verifies the SQL Server EF Core migration for <see cref="CourseQuizAttemptResult"/> against a newly created,
   /// uniquely named, isolated LocalDB instance and disposable databases created exclusively for this test run.
   /// </summary>
   [NonParallelizable]
   [System.Runtime.Versioning.SupportedOSPlatform("windows")]
   public partial class CourseQuizAttemptResultMigrationTests
   {
      private const string PriorMigrationId = "20261213165011_CourseDraftStatus";
      private const string TargetMigrationId = "20261226204013_CourseQuizAttemptResults";
      private const string HistoryTableName = "__CourseDbMigrationsHistory";

      private static readonly DateTime SampleAttemptedAtUtc =
         new DateTime(2026, 12, 26, 20, 15, 30, DateTimeKind.Utc).AddTicks(1234567);

      private readonly List<string> verifiedOwnedDatabases = new();
      private string instanceName = null!;
      private string tempDirectoryPath = null!;
      private string? verifiedInstanceDirectoryPath;
      private bool verifiedTempDirectoryOwnership;
      private bool verifiedInstanceOwnership;

      [OneTimeSetUp]
      public async Task OneTimeSetUp()
      {
         Assert.That(OperatingSystem.IsWindows(), Is.True, "SQL Server LocalDB verification requires Windows.");

         var currentWindowsUser = WindowsIdentity.GetCurrent().Name;
         Assert.That(currentWindowsUser, Is.Not.Empty);

         instanceName = $"ag07_{Guid.NewGuid():N}"[..15];
         var expectedInstanceFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft",
            "Microsoft SQL Server Local DB",
            "Instances",
            instanceName);

         var existingInstances = ListLocalDbInstances();
         if (existingInstances.Contains(instanceName, StringComparer.OrdinalIgnoreCase) || Directory.Exists(expectedInstanceFolder))
         {
            throw new InvalidOperationException(
               $"Dedicated LocalDB instance '{instanceName}' or its folder already exists. Refusing to fall back or modify existing state.");
         }

         tempDirectoryPath = Path.Combine(Path.GetTempPath(), $"ag07_sql_{instanceName}_{Guid.NewGuid():N}");
         if (Directory.Exists(tempDirectoryPath))
         {
            throw new InvalidOperationException(
               $"Disposable database directory '{tempDirectoryPath}' already exists. Refusing to proceed.");
         }

         Directory.CreateDirectory(tempDirectoryPath);
         if (!Directory.Exists(tempDirectoryPath) || Directory.EnumerateFileSystemEntries(tempDirectoryPath).Any())
         {
            throw new InvalidOperationException(
               $"Disposable database directory '{tempDirectoryPath}' could not be verified as empty and owned by this run.");
         }
         verifiedTempDirectoryOwnership = true;

         var createOutput = RunSqlLocalDb($"create \"{instanceName}\" -s");
         var infoFields = ParseLocalDbInfo(RunSqlLocalDb($"info \"{instanceName}\""));

         var reportedName = GetRequiredInfoField(infoFields, "Name");
         var reportedOwner = GetRequiredInfoField(infoFields, "Owner");
         var reportedAutoCreate = GetRequiredInfoField(infoFields, "Auto-create");
         var reportedState = GetRequiredInfoField(infoFields, "State");
         var reportedPipe = GetRequiredInfoField(infoFields, "Instance pipe name");

         if (!string.Equals(reportedName, instanceName, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(reportedOwner, currentWindowsUser, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(reportedAutoCreate, "No", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(reportedState, "Running", StringComparison.OrdinalIgnoreCase)
            || !reportedPipe.StartsWith(@"np:\\.\pipe\LOCALDB#", StringComparison.OrdinalIgnoreCase))
         {
            throw new InvalidOperationException(
               $"LocalDB instance '{instanceName}' failed metadata ownership verification: Name='{reportedName}', Owner='{reportedOwner}', AutoCreate='{reportedAutoCreate}', State='{reportedState}', Pipe='{reportedPipe}'.");
         }

         await using var masterConnection = new SqlConnection(BuildConnectionString("master"));
         await masterConnection.OpenAsync();
         await using var verifyCommand = masterConnection.CreateCommand();
         verifyCommand.CommandText = """
            SELECT
               DB_NAME(),
               SUSER_SNAME(),
               (SELECT physical_name FROM sys.master_files WHERE database_id = 1 AND file_id = 1),
               (SELECT COUNT(*) FROM sys.databases WHERE database_id > 4);
            """;

         await using var reader = await verifyCommand.ExecuteReaderAsync();
         Assert.That(await reader.ReadAsync(), Is.True);
         var currentDatabase = reader.GetString(0);
         var sqlLogin = reader.GetString(1);
         var masterMdfPath = reader.GetString(2);
         var userDatabaseCount = reader.GetInt32(3);

         var masterDirectory = Path.GetFullPath(Path.GetDirectoryName(masterMdfPath)!);
         var normalizedExpectedFolder = Path.GetFullPath(expectedInstanceFolder);

         if (!string.Equals(currentDatabase, "master", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(sqlLogin, currentWindowsUser, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(masterDirectory, normalizedExpectedFolder, StringComparison.OrdinalIgnoreCase)
            || userDatabaseCount != 0)
         {
            throw new InvalidOperationException(
               $"LocalDB SQL Server identity verification failed: CurrentDb='{currentDatabase}', Login='{sqlLogin}', MasterMdf='{masterMdfPath}', UserDbCount={userDatabaseCount}.");
         }

         verifiedInstanceOwnership = true;
         verifiedInstanceDirectoryPath = normalizedExpectedFolder;

         TestContext.Progress.WriteLine($"[AG-07 LocalDB] Created & verified dedicated instance: {instanceName}");
         TestContext.Progress.WriteLine($"[AG-07 LocalDB] Create output: {createOutput.Trim()}");
         TestContext.Progress.WriteLine($"[AG-07 LocalDB] Owner: {reportedOwner} | Pipe: {reportedPipe}");
         TestContext.Progress.WriteLine($"[AG-07 LocalDB] Master MDF: {masterMdfPath} | Existing user DBs: {userDatabaseCount}");
         TestContext.Progress.WriteLine($"[AG-07 LocalDB] Disposable DB directory: {tempDirectoryPath}");
      }

      [OneTimeTearDown]
      public async Task OneTimeTearDown()
      {
         SqlConnection.ClearAllPools();

         if (verifiedInstanceOwnership)
         {
            foreach (var databaseName in verifiedOwnedDatabases.ToArray())
            {
               await DropVerifiedOwnedDatabaseAsync(databaseName);
            }

            SqlConnection.ClearAllPools();
            var stopOutput = RunSqlLocalDb($"stop \"{instanceName}\" -k");
            var deleteOutput = RunSqlLocalDb($"delete \"{instanceName}\"");
            var remainingInstances = ListLocalDbInstances();

            if (remainingInstances.Contains(instanceName, StringComparer.OrdinalIgnoreCase))
            {
               throw new InvalidOperationException(
                  $"Dedicated LocalDB instance '{instanceName}' remained registered after delete.");
            }

            if (verifiedInstanceDirectoryPath is not null)
            {
               DeleteDirectoryWithRetry(verifiedInstanceDirectoryPath);
            }

            TestContext.Progress.WriteLine(
               $"[AG-07 LocalDB] Cleaned up dedicated instance '{instanceName}' (stop: '{stopOutput.Trim()}', delete: '{deleteOutput.Trim()}').");
         }

         if (verifiedTempDirectoryOwnership && Directory.Exists(tempDirectoryPath))
         {
            DeleteDirectoryWithRetry(tempDirectoryPath);
            TestContext.Progress.WriteLine($"[AG-07 LocalDB] Removed disposable DB directory: {tempDirectoryPath}");
         }
      }

      [Test]
      public async Task T01_Upgrade_from_CourseDraftStatus_creates_expected_QuizAttemptResults_schema_and_preserves_seeded_data_and_history()
      {
         await using var disposableDb = await CreateVerifiedDisposableDatabaseAsync("schema");

         await disposableDb.MigrateToAsync(PriorMigrationId);

         await using (var preCheckConnection = await disposableDb.OpenConnectionAsync())
         {
            var customHistoryExists = await ObjectExistsAsync(preCheckConnection, $"dbo.{HistoryTableName}", "U");
            var defaultHistoryExists = await ObjectExistsAsync(preCheckConnection, "dbo.__EFMigrationsHistory", "U");
            var attemptTableExistsBeforeAg07 = await ObjectExistsAsync(preCheckConnection, "dbo.QuizAttemptResults", "U");

            Assert.Multiple(() =>
            {
               Assert.That(customHistoryExists, Is.True);
               Assert.That(defaultHistoryExists, Is.False);
               Assert.That(attemptTableExistsBeforeAg07, Is.False);
            });

            var historyBefore = await ReadMigrationHistoryAsync(preCheckConnection);
            Assert.That(historyBefore, Is.Not.Empty);
            Assert.That(historyBefore[^1], Is.EqualTo(PriorMigrationId));
            Assert.That(historyBefore, Does.Not.Contain(TargetMigrationId));
         }

         await using (var preContext = disposableDb.NewContext())
         {
            var pendingBefore = (await preContext.Database.GetPendingMigrationsAsync()).ToArray();
            Assert.That(pendingBefore, Is.EqualTo(new[] { TargetMigrationId, GrantMigrationId, ProgressMigrationId }));
         }

         var seeded = await SeedSyntheticCourseAndQuizzesAsync(disposableDb);

         await disposableDb.MigrateToAsync(TargetMigrationId);

         await using (var postContext = disposableDb.NewContext())
         {
            Assert.That(await postContext.Database.GetPendingMigrationsAsync(), Is.EqualTo(new[] { GrantMigrationId, ProgressMigrationId }));

            var category = await postContext.Categories.AsNoTracking().SingleAsync(i => i.Id == seeded.CategoryId);
            var course = await postContext.Courses.AsNoTracking().SingleAsync(i => i.Id == seeded.CourseId);
            var section = await postContext.Sections.AsNoTracking().SingleAsync(i => i.Id == seeded.SectionId);
            var primaryQuiz = await postContext.Set<CourseQuiz>().AsNoTracking().SingleAsync(i => i.Id == seeded.PrimaryQuiz.Id);
            var secondaryQuiz = await postContext.Set<CourseQuiz>().AsNoTracking().SingleAsync(i => i.Id == seeded.SecondaryQuiz.Id);

            Assert.Multiple(() =>
            {
               Assert.That(category.Name, Is.EqualTo("Synthetic migration category"));
               Assert.That(course.Name, Is.EqualTo("Synthetic migration draft"));
               Assert.That(course.IsDraft, Is.True);
               Assert.That(section.Name, Is.EqualTo("Synthetic section"));
               Assert.That(primaryQuiz.Title, Is.EqualTo("Primary synthetic quiz"));
               Assert.That(primaryQuiz.Questions.Select(q => q.CorrectOptionIndex), Is.EqualTo(new[] { 0, 1, 2 }));
               Assert.That(secondaryQuiz.Title, Is.EqualTo("Secondary synthetic quiz"));
               Assert.That(secondaryQuiz.Questions.Single().CorrectOptionIndex, Is.EqualTo(1));
            });
         }

         await using var connection = await disposableDb.OpenConnectionAsync();
         var historyAfter = await ReadMigrationHistoryAsync(connection);
         Assert.That(historyAfter[^2], Is.EqualTo(PriorMigrationId));
         Assert.That(historyAfter[^1], Is.EqualTo(TargetMigrationId));

         var columns = await ReadTableColumnsAsync(connection, "QuizAttemptResults");
         var expectedColumns = new (string Name, string TypeName, short MaxLength, byte Scale, bool IsNullable, bool IsIdentity, bool HasDefault)[]
         {
            ("AttemptId", "uniqueidentifier", 16, 0, false, false, false),
            ("QuizId", "int", 4, 0, false, false, false),
            ("LearnerSubject", "nvarchar", 900, 0, false, false, false),
            ("TotalQuestionCount", "int", 4, 0, false, false, false),
            ("CorrectAnswerCount", "int", 4, 0, false, false, false),
            ("AttemptedAtUtc", "datetime2", 8, 7, false, false, false)
         };

         var indexes = await ReadTableIndexesAsync(connection, "QuizAttemptResults");
         var foreignKeys = await ReadForeignKeysAsync(connection, "QuizAttemptResults");
         var checkConstraints = await ReadCheckConstraintsAsync(connection, "QuizAttemptResults");

         Assert.Multiple(() =>
         {
            Assert.That(columns, Is.EqualTo(expectedColumns));
            Assert.That(columns.Select(c => c.Name), Is.EqualTo(new[]
            {
               "AttemptId",
               "QuizId",
               "LearnerSubject",
               "TotalQuestionCount",
               "CorrectAnswerCount",
               "AttemptedAtUtc"
            }));
            Assert.That(columns.Select(c => c.Name), Has.None.Contains("Score").IgnoreCase
               .And.None.Contains("Percent").IgnoreCase
               .And.None.Contains("Selected").IgnoreCase
               .And.None.Contains("Answers").IgnoreCase
               .And.None.Contains("Option").IgnoreCase
               .And.None.Contains("Key").IgnoreCase);

            Assert.That(indexes, Is.EquivalentTo(new[]
            {
               ("PK_QuizAttemptResults", true, true, "AttemptId"),
               ("IX_QuizAttemptResults_QuizId", false, false, "QuizId"),
               ("IX_QuizAttemptResults_LearnerSubject_QuizId", false, false, "LearnerSubject,QuizId")
            }));
            Assert.That(indexes.Where(i => i.IsUnique).Select(i => i.Name), Is.EqualTo(new[] { "PK_QuizAttemptResults" }));

            Assert.That(foreignKeys, Is.EqualTo(new[]
            {
               ("FK_QuizAttemptResults_Quizzes_QuizId", "QuizId", "Quizzes", "Id", "NO_ACTION")
            }));

            Assert.That(checkConstraints.Select(c => (c.Name, c.IsDisabled, c.IsNotTrusted)), Is.EquivalentTo(new[]
            {
               ("CK_QuizAttemptResults_Counts", false, false),
               ("CK_QuizAttemptResults_LearnerSubject", false, false)
            }));
         });
      }

      [Test]
      public async Task T02_Score_and_Utc_round_trip_duplicate_AttemptId_rejection_and_distinct_attempts_for_same_learner_and_quiz()
      {
         await using var disposableDb = await CreateVerifiedDisposableDatabaseAsync("roundtrip");
         await disposableDb.MigrateToAsync(PriorMigrationId);
         var seeded = await SeedSyntheticCourseAndQuizzesAsync(disposableDb);
         await disposableDb.MigrateToAsync(TargetMigrationId);

         var callerAttemptId = Guid.Parse("7d9a6d2e-4f13-48a8-9e11-5a8e4162c901");
         var original = CourseQuizAttemptResult.Record(
            callerAttemptId,
            seeded.PrimaryQuiz,
            "learner-sql-01",
            new[] { 0, 1, 0 },
            SampleAttemptedAtUtc);

         await using (var writeContext = disposableDb.NewContext())
         {
            var outcome = await new CourseQuizAttemptResultRepository(writeContext).SaveAsync(original);
            Assert.That(outcome.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
         }

         await using (var readContext = disposableDb.NewContext())
         {
            var loaded = await new CourseQuizAttemptResultRepository(readContext).GetAsync(callerAttemptId, "learner-sql-01");
            Assert.Multiple(() =>
            {
               Assert.That(loaded, Is.Not.Null);
               Assert.That(loaded!.AttemptId, Is.EqualTo(callerAttemptId));
               Assert.That(loaded.QuizId, Is.EqualTo(seeded.PrimaryQuiz.Id));
               Assert.That(loaded.LearnerSubject, Is.EqualTo("learner-sql-01"));
               Assert.That(loaded.TotalQuestionCount, Is.EqualTo(3));
               Assert.That(loaded.CorrectAnswerCount, Is.EqualTo(2));
               Assert.That(loaded.Score, Is.EqualTo(new CourseQuizScore(3, 2)));
               Assert.That(loaded.Score.Score, Is.EqualTo(66.67m));
               Assert.That(loaded.AttemptedAtUtc, Is.EqualTo(SampleAttemptedAtUtc));
               Assert.That(loaded.AttemptedAtUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
               Assert.That(loaded.IsSameOutcomeAs(original), Is.True);
            });
         }

         // Direct duplicate AttemptId rejection at SQL Server primary key level (error 2627).
         await using (var duplicateContext = disposableDb.NewContext())
         {
            duplicateContext.QuizAttemptResults.Add(CourseQuizAttemptResult.Record(
               callerAttemptId,
               seeded.PrimaryQuiz,
               "learner-sql-02",
               new[] { 0, 1, 2 },
               SampleAttemptedAtUtc.AddMinutes(5)));

            var duplicateError = Assert.ThrowsAsync<DbUpdateException>(() => duplicateContext.SaveChangesAsync());
            Assert.That(duplicateError!.InnerException, Is.InstanceOf<SqlException>());
            var sqlError = (SqlException)duplicateError.InnerException!;
            Assert.That(sqlError.Number, Is.EqualTo(2627));
            Assert.That(sqlError.Message, Does.Contain("PK_QuizAttemptResults"));
         }

         // Repository idempotent retry vs conflicting retry over SQL Server.
         await using (var retryContext = disposableDb.NewContext())
         {
            var repository = new CourseQuizAttemptResultRepository(retryContext);
            var identicalRetry = await repository.SaveAsync(CourseQuizAttemptResult.Record(
               callerAttemptId,
               seeded.PrimaryQuiz,
               "learner-sql-01",
               new[] { 0, 1, 0 },
               SampleAttemptedAtUtc));
            var conflictingRetry = await repository.SaveAsync(CourseQuizAttemptResult.Record(
               callerAttemptId,
               seeded.PrimaryQuiz,
               "learner-sql-01",
               new[] { 0, 1, 2 },
               SampleAttemptedAtUtc));

            Assert.Multiple(() =>
            {
               Assert.That(identicalRetry.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.AlreadyRecorded));
               Assert.That(conflictingRetry.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Conflict));
               Assert.That(conflictingRetry.Result, Is.Null);
            });
         }

         // Distinct AttemptIds for the exact same LearnerSubject and QuizId succeed without uniqueness restriction.
         var additionalAttempts = new[]
         {
            CourseQuizAttemptResult.Record(Guid.NewGuid(), seeded.PrimaryQuiz, "learner-sql-01", new[] { 1, 0, 0 }, SampleAttemptedAtUtc.AddSeconds(10)),
            CourseQuizAttemptResult.Record(Guid.NewGuid(), seeded.PrimaryQuiz, "learner-sql-01", new[] { 0, 0, 0 }, SampleAttemptedAtUtc.AddSeconds(20)),
            CourseQuizAttemptResult.Record(Guid.NewGuid(), seeded.PrimaryQuiz, "learner-sql-01", new[] { 0, 1, 2 }, SampleAttemptedAtUtc.AddSeconds(30))
         };

         foreach (var attempt in additionalAttempts)
         {
            await using var context = disposableDb.NewContext();
            var saveOutcome = await new CourseQuizAttemptResultRepository(context).SaveAsync(attempt);
            Assert.That(saveOutcome.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
         }

         await using (var verifyContext = disposableDb.NewContext())
         {
            var sameLearnerAndQuiz = await verifyContext.QuizAttemptResults.AsNoTracking()
               .Where(i => i.LearnerSubject == "learner-sql-01" && i.QuizId == seeded.PrimaryQuiz.Id)
               .OrderBy(i => i.AttemptedAtUtc)
               .ToListAsync();

            Assert.That(sameLearnerAndQuiz, Has.Count.EqualTo(4));
            Assert.That(sameLearnerAndQuiz.Select(i => i.Score.Score), Is.EqualTo(new[] { 66.67m, 0m, 33.33m, 100m }));
            Assert.That(sameLearnerAndQuiz.Select(i => i.AttemptedAtUtc.Kind), Is.All.EqualTo(DateTimeKind.Utc));
         }
      }

      [Test]
      public async Task T03_Check_constraints_reject_invalid_counts_and_empty_subject_while_allowing_valid_boundaries()
      {
         await using var disposableDb = await CreateVerifiedDisposableDatabaseAsync("constraints");
         await disposableDb.MigrateToAsync(PriorMigrationId);
         var seeded = await SeedSyntheticCourseAndQuizzesAsync(disposableDb);
         await disposableDb.MigrateToAsync(TargetMigrationId);

         await using var connection = await disposableDb.OpenConnectionAsync();

         async Task<int> RawInsertAsync(string? learnerSubject, int total, int correct)
         {
            await using var command = connection.CreateCommand();
            command.CommandText = """
               INSERT INTO dbo.QuizAttemptResults
                  (AttemptId, QuizId, LearnerSubject, TotalQuestionCount, CorrectAnswerCount, AttemptedAtUtc)
               VALUES
                  (@id, @quizId, @learner, @total, @correct, @attemptedAtUtc);
               """;
            command.Parameters.AddWithValue("@id", Guid.NewGuid());
            command.Parameters.AddWithValue("@quizId", seeded.PrimaryQuiz.Id);
            command.Parameters.AddWithValue("@learner", (object?)learnerSubject ?? DBNull.Value);
            command.Parameters.AddWithValue("@total", total);
            command.Parameters.AddWithValue("@correct", correct);
            command.Parameters.AddWithValue("@attemptedAtUtc", SampleAttemptedAtUtc);
            return await command.ExecuteNonQueryAsync();
         }

         var zeroTotal = Assert.ThrowsAsync<SqlException>(() => RawInsertAsync("learner-valid", 0, 0));
         var negativeTotal = Assert.ThrowsAsync<SqlException>(() => RawInsertAsync("learner-valid", -2, 0));
         var negativeCorrect = Assert.ThrowsAsync<SqlException>(() => RawInsertAsync("learner-valid", 3, -1));
         var correctExceedsTotal = Assert.ThrowsAsync<SqlException>(() => RawInsertAsync("learner-valid", 3, 4));
         var emptySubject = Assert.ThrowsAsync<SqlException>(() => RawInsertAsync("", 3, 1));
         var whitespaceOnlySubject = Assert.ThrowsAsync<SqlException>(() => RawInsertAsync("   ", 3, 1));
         var nullSubject = Assert.ThrowsAsync<SqlException>(() => RawInsertAsync(null, 3, 1));
         var overlongSubject = Assert.ThrowsAsync<SqlException>(() => RawInsertAsync(new string('x', 451), 3, 1));

         Assert.Multiple(() =>
         {
            foreach (var countFailure in new[] { zeroTotal, negativeTotal, negativeCorrect, correctExceedsTotal })
            {
               Assert.That(countFailure!.Number, Is.EqualTo(547));
               Assert.That(countFailure.Message, Does.Contain("CK_QuizAttemptResults_Counts"));
            }

            foreach (var subjectFailure in new[] { emptySubject, whitespaceOnlySubject })
            {
               Assert.That(subjectFailure!.Number, Is.EqualTo(547));
               Assert.That(subjectFailure.Message, Does.Contain("CK_QuizAttemptResults_LearnerSubject"));
            }

            Assert.That(nullSubject!.Number, Is.EqualTo(515));
            Assert.That(overlongSubject!.Number, Is.EqualTo(2628).Or.EqualTo(8152));
         });

         Assert.That(await RawInsertAsync("learner-min-bound", 1, 0), Is.EqualTo(1));
         Assert.That(await RawInsertAsync(new string('s', 450), 1, 1), Is.EqualTo(1));

         await using var verifyContext = disposableDb.NewContext();
         Assert.That(await verifyContext.QuizAttemptResults.CountAsync(), Is.EqualTo(2));
      }

      [Test]
      public async Task T04_Foreign_key_rejects_missing_quiz_and_restricts_quiz_and_parent_cascade_deletion()
      {
         await using var disposableDb = await CreateVerifiedDisposableDatabaseAsync("fk_restrict");
         await disposableDb.MigrateToAsync(PriorMigrationId);
         var seeded = await SeedSyntheticCourseAndQuizzesAsync(disposableDb);
         await disposableDb.MigrateToAsync(TargetMigrationId);

         var missingQuiz = new CourseQuiz("Missing", new[] { new CourseQuizQuestion("Q?", new[] { "A", "B" }, 0) })
         {
            Id = seeded.PrimaryQuiz.Id + 9999
         };

         await using (var repoContext = disposableDb.NewContext())
         {
            var outcome = await new CourseQuizAttemptResultRepository(repoContext).SaveAsync(
               CourseQuizAttemptResult.Record(Guid.NewGuid(), missingQuiz, "learner-1", new[] { 0 }, SampleAttemptedAtUtc));
            Assert.That(outcome.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.QuizNotFound));
         }

         await using (var fkContext = disposableDb.NewContext())
         {
            fkContext.QuizAttemptResults.Add(
               CourseQuizAttemptResult.Record(Guid.NewGuid(), missingQuiz, "learner-1", new[] { 0 }, SampleAttemptedAtUtc));
            var fkException = Assert.ThrowsAsync<DbUpdateException>(() => fkContext.SaveChangesAsync());
            Assert.That(fkException!.InnerException, Is.InstanceOf<SqlException>());
            var sqlError = (SqlException)fkException.InnerException!;
            Assert.That(sqlError.Number, Is.EqualTo(547));
            Assert.That(sqlError.Message, Does.Contain("FK_QuizAttemptResults_Quizzes_QuizId"));
         }

         var recordedAttemptId = Guid.NewGuid();
         await using (var saveContext = disposableDb.NewContext())
         {
            var saved = await new CourseQuizAttemptResultRepository(saveContext).SaveAsync(
               CourseQuizAttemptResult.Record(recordedAttemptId, seeded.PrimaryQuiz, "learner-1", new[] { 0, 1, 2 }, SampleAttemptedAtUtc));
            Assert.That(saved.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
         }

         await using var connection = await disposableDb.OpenConnectionAsync();

         // Deleting a quiz that has NO attempts still works normally.
         await using (var deleteUnreferencedQuiz = connection.CreateCommand())
         {
            deleteUnreferencedQuiz.CommandText = "DELETE FROM dbo.Quizzes WHERE Id = @quizId;";
            deleteUnreferencedQuiz.Parameters.AddWithValue("@quizId", seeded.SecondaryQuiz.Id);
            Assert.That(await deleteUnreferencedQuiz.ExecuteNonQueryAsync(), Is.EqualTo(1));
         }

         // Direct SQL delete of the referenced quiz is blocked by FK_QuizAttemptResults_Quizzes_QuizId.
         var directQuizDeleteError = Assert.ThrowsAsync<SqlException>(async () =>
         {
            await using var deleteReferencedQuiz = connection.CreateCommand();
            deleteReferencedQuiz.CommandText = "DELETE FROM dbo.Quizzes WHERE Id = @quizId;";
            deleteReferencedQuiz.Parameters.AddWithValue("@quizId", seeded.PrimaryQuiz.Id);
            await deleteReferencedQuiz.ExecuteNonQueryAsync();
         });

         // EF Core delete of the referenced quiz is also blocked.
         DbUpdateException? efQuizDeleteError;
         await using (var deleteContext = disposableDb.NewContext())
         {
            var trackedQuiz = await deleteContext.Set<CourseQuiz>().SingleAsync(i => i.Id == seeded.PrimaryQuiz.Id);
            deleteContext.Set<CourseQuiz>().Remove(trackedQuiz);
            efQuizDeleteError = Assert.ThrowsAsync<DbUpdateException>(() => deleteContext.SaveChangesAsync());
         }

         // Parent Section cascade delete -> Quizzes is also blocked when QuizAttemptResults reference the quiz.
         var cascadeSectionDeleteError = Assert.ThrowsAsync<SqlException>(async () =>
         {
            await using var deleteSection = connection.CreateCommand();
            deleteSection.CommandText = "DELETE FROM dbo.Sections WHERE Id = @sectionId;";
            deleteSection.Parameters.AddWithValue("@sectionId", seeded.SectionId);
            await deleteSection.ExecuteNonQueryAsync();
         });

         Assert.Multiple(() =>
         {
            Assert.That(directQuizDeleteError!.Number, Is.EqualTo(547));
            Assert.That(directQuizDeleteError.Message, Does.Contain("FK_QuizAttemptResults_Quizzes_QuizId"));
            Assert.That(efQuizDeleteError!.InnerException, Is.InstanceOf<SqlException>());
            Assert.That(((SqlException)efQuizDeleteError.InnerException!).Number, Is.EqualTo(547));
            Assert.That(efQuizDeleteError.InnerException.Message, Does.Contain("FK_QuizAttemptResults_Quizzes_QuizId"));
            Assert.That(cascadeSectionDeleteError!.Number, Is.EqualTo(547));
            Assert.That(cascadeSectionDeleteError.Message, Does.Contain("FK_QuizAttemptResults_Quizzes_QuizId"));
         });

         await using var verifyContext = disposableDb.NewContext();
         Assert.That(await verifyContext.Set<CourseQuiz>().AnyAsync(i => i.Id == seeded.PrimaryQuiz.Id), Is.True);
         var preservedAttempt = await new CourseQuizAttemptResultRepository(verifyContext).GetAsync(recordedAttemptId, "learner-1");
         Assert.That(preservedAttempt, Is.Not.Null);
         Assert.That(preservedAttempt!.Score.Score, Is.EqualTo(100m));
      }

      [Test]
      public async Task T05_Down_removes_only_QuizAttemptResults_preserving_prior_schema_and_data_and_Up_succeeds_again()
      {
         await using var disposableDb = await CreateVerifiedDisposableDatabaseAsync("rollback_reapply");
         await disposableDb.MigrateToAsync(PriorMigrationId);

         await using var connection = await disposableDb.OpenConnectionAsync();
         var tablesBeforeAg07 = await ReadUserTableNamesAsync(connection);
         Assert.That(tablesBeforeAg07, Does.Not.Contain("QuizAttemptResults"));

         var seeded = await SeedSyntheticCourseAndQuizzesAsync(disposableDb);

         await disposableDb.MigrateToAsync(TargetMigrationId);
         await using (var firstUpContext = disposableDb.NewContext())
         {
            var initialSave = await new CourseQuizAttemptResultRepository(firstUpContext).SaveAsync(
               CourseQuizAttemptResult.Record(Guid.NewGuid(), seeded.PrimaryQuiz, "learner-before-down", new[] { 0, 1, 0 }, SampleAttemptedAtUtc));
            Assert.That(initialSave.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
         }

         var tablesAtAg07 = await ReadUserTableNamesAsync(connection);
         Assert.That(tablesAtAg07, Is.EquivalentTo(tablesBeforeAg07.Append("QuizAttemptResults")));

         // Roll back AG-07 (Down).
         await disposableDb.MigrateToAsync(PriorMigrationId);

         var attemptTableExistsAfterDown = await ObjectExistsAsync(connection, "dbo.QuizAttemptResults", "U");
         var tablesAfterDown = await ReadUserTableNamesAsync(connection);
         var historyAfterDown = await ReadMigrationHistoryAsync(connection);

         Assert.Multiple(() =>
         {
            Assert.That(attemptTableExistsAfterDown, Is.False);
            Assert.That(tablesAfterDown, Is.EqualTo(tablesBeforeAg07));
            Assert.That(historyAfterDown[^1], Is.EqualTo(PriorMigrationId));
            Assert.That(historyAfterDown, Does.Not.Contain(TargetMigrationId));
         });

         await using (var afterDownContext = disposableDb.NewContext())
         {
            Assert.That(await afterDownContext.Database.GetPendingMigrationsAsync(), Is.EqualTo(new[] { TargetMigrationId, GrantMigrationId, ProgressMigrationId }));
            var preservedQuiz = await afterDownContext.Set<CourseQuiz>().AsNoTracking().SingleAsync(i => i.Id == seeded.PrimaryQuiz.Id);
            Assert.That(preservedQuiz.Title, Is.EqualTo("Primary synthetic quiz"));
            Assert.That(preservedQuiz.Questions, Has.Count.EqualTo(3));
         }

         // Re-apply AG-07 (Up again).
         await disposableDb.MigrateToAsync(TargetMigrationId);

         var attemptTableExistsAfterReUp = await ObjectExistsAsync(connection, "dbo.QuizAttemptResults", "U");
         var tablesAfterReUp = await ReadUserTableNamesAsync(connection);
         var historyAfterReUp = await ReadMigrationHistoryAsync(connection);
         Assert.Multiple(() =>
         {
            Assert.That(attemptTableExistsAfterReUp, Is.True);
            Assert.That(tablesAfterReUp, Is.EquivalentTo(tablesBeforeAg07.Append("QuizAttemptResults")));
            Assert.That(historyAfterReUp[^1], Is.EqualTo(TargetMigrationId));
         });

         var reappliedAttemptId = Guid.NewGuid();
         var reappliedTimestamp = new DateTime(2026, 12, 26, 21, 45, 12, DateTimeKind.Utc).AddTicks(7654321);
         await using (var secondUpContext = disposableDb.NewContext())
         {
            Assert.That(await secondUpContext.Database.GetPendingMigrationsAsync(), Is.EqualTo(new[] { GrantMigrationId, ProgressMigrationId }));
            Assert.That(await secondUpContext.QuizAttemptResults.CountAsync(), Is.Zero);

            var reappliedSave = await new CourseQuizAttemptResultRepository(secondUpContext).SaveAsync(
               CourseQuizAttemptResult.Record(reappliedAttemptId, seeded.PrimaryQuiz, "learner-after-reup", new[] { 0, 1, 2 }, reappliedTimestamp));
            Assert.That(reappliedSave.Status, Is.EqualTo(CourseQuizAttemptSaveStatus.Created));
         }

         await using (var verifyReUpContext = disposableDb.NewContext())
         {
            var reloaded = await new CourseQuizAttemptResultRepository(verifyReUpContext).GetAsync(reappliedAttemptId, "learner-after-reup");
            Assert.Multiple(() =>
            {
               Assert.That(reloaded, Is.Not.Null);
               Assert.That(reloaded!.Score, Is.EqualTo(new CourseQuizScore(3, 3)));
               Assert.That(reloaded.Score.Score, Is.EqualTo(100m));
               Assert.That(reloaded.AttemptedAtUtc, Is.EqualTo(reappliedTimestamp));
               Assert.That(reloaded.AttemptedAtUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
            });
         }
      }

      private static async Task<SeededQuizGraph> SeedSyntheticCourseAndQuizzesAsync(DisposableSqlDatabase database)
      {
         var category = new CourseCategory(Guid.NewGuid(), "Synthetic migration category", null);
         var draft = CourseDefinition.CreateDraft(
            new CourseDraftDetails(
               "Synthetic migration draft",
               "Synthetic summary",
               "Synthetic description",
               0m,
               new Blob("https://example.invalid/cover.png"),
               new Blob("https://example.invalid/intro.mp4"),
               category.Id,
               SkillLevel.BEGINNER),
            "synthetic-instructor");

         var primaryQuiz = new CourseQuiz("Primary synthetic quiz", new[]
         {
            new CourseQuizQuestion("First?", new[] { "A", "B" }, 0),
            new CourseQuizQuestion("Second?", new[] { "A", "B" }, 1),
            new CourseQuizQuestion("Third?", new[] { "A", "B", "C" }, 2)
         });
         var secondaryQuiz = new CourseQuiz("Secondary synthetic quiz", new[]
         {
            new CourseQuizQuestion("Bonus?", new[] { "No", "Yes" }, 1)
         });

         draft.EditDraft(
            null,
            new CourseDraftSectionEdit(
               null,
               "Synthetic section",
               new CourseDocumentContent(0, "Synthetic notes", new Blob("https://example.invalid/notes.pdf")),
               primaryQuiz,
               new CourseAssignment("Synthetic assignment", "Describe the invariant.")));
         draft.Sections.Single().AddQuiz(secondaryQuiz);

         await using var context = database.NewContext();
         context.Categories.Add(category);
         context.Courses.Add(draft);
         await context.SaveChangesAsync();

         var section = draft.Sections.Single();
         return new SeededQuizGraph(category.Id, draft.Id, section.Id, primaryQuiz, secondaryQuiz);
      }

      private async Task<DisposableSqlDatabase> CreateVerifiedDisposableDatabaseAsync(string label)
      {
         if (!verifiedInstanceOwnership || !verifiedTempDirectoryOwnership)
            throw new InvalidOperationException("Dedicated LocalDB instance ownership was not verified.");

         var databaseName = $"Ag07_{label}_{Guid.NewGuid():N}";
         var mdfPath = Path.GetFullPath(Path.Combine(tempDirectoryPath, $"{databaseName}.mdf"));
         var ldfPath = Path.GetFullPath(Path.Combine(tempDirectoryPath, $"{databaseName}_log.ldf"));

         if (File.Exists(mdfPath) || File.Exists(ldfPath))
            throw new InvalidOperationException($"Database files for '{databaseName}' already exist.");

         await using (var masterConnection = new SqlConnection(BuildConnectionString("master")))
         {
            await masterConnection.OpenAsync();
            await using (var existsCommand = masterConnection.CreateCommand())
            {
               existsCommand.CommandText = "SELECT DB_ID(@dbName);";
               existsCommand.Parameters.AddWithValue("@dbName", databaseName);
               var existingId = await existsCommand.ExecuteScalarAsync();
               if (existingId is not null and not DBNull)
                  throw new InvalidOperationException($"Database '{databaseName}' already exists on '{instanceName}'.");
            }

            await using (var createCommand = masterConnection.CreateCommand())
            {
               createCommand.CommandText = $"""
                  CREATE DATABASE [{databaseName}]
                  ON PRIMARY (NAME = N'{databaseName}', FILENAME = N'{mdfPath}')
                  LOG ON (NAME = N'{databaseName}_log', FILENAME = N'{ldfPath}');
                  """;
               await createCommand.ExecuteNonQueryAsync();
            }
         }

         var databaseConnectionString = BuildConnectionString(databaseName);
         await using (var targetConnection = new SqlConnection(databaseConnectionString))
         {
            await targetConnection.OpenAsync();
            await using var verifyCommand = targetConnection.CreateCommand();
            verifyCommand.CommandText = """
               SELECT
                  DB_NAME(),
                  (SELECT physical_name FROM sys.database_files WHERE type = 0),
                  (SELECT physical_name FROM sys.database_files WHERE type = 1),
                  (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0);
               """;

            await using var reader = await verifyCommand.ExecuteReaderAsync();
            Assert.That(await reader.ReadAsync(), Is.True);
            var actualDbName = reader.GetString(0);
            var actualMdfPath = Path.GetFullPath(reader.GetString(1));
            var actualLdfPath = Path.GetFullPath(reader.GetString(2));
            var existingUserTables = reader.GetInt32(3);

            if (!string.Equals(actualDbName, databaseName, StringComparison.Ordinal)
               || !string.Equals(actualMdfPath, mdfPath, StringComparison.OrdinalIgnoreCase)
               || !string.Equals(actualLdfPath, ldfPath, StringComparison.OrdinalIgnoreCase)
               || existingUserTables != 0)
            {
               throw new InvalidOperationException(
                  $"Disposable database target verification failed for '{databaseName}': ActualDb='{actualDbName}', Mdf='{actualMdfPath}', Ldf='{actualLdfPath}', Tables={existingUserTables}.");
            }
         }

         verifiedOwnedDatabases.Add(databaseName);
         TestContext.Progress.WriteLine($"[AG-07 LocalDB] Verified disposable database target: {databaseName} ({mdfPath})");
         return new DisposableSqlDatabase(this, databaseName, databaseConnectionString);
      }

      private async Task DropVerifiedOwnedDatabaseAsync(string databaseName)
      {
         if (!verifiedInstanceOwnership || !verifiedOwnedDatabases.Contains(databaseName, StringComparer.Ordinal))
            return;

         SqlConnection.ClearAllPools();
         await using var masterConnection = new SqlConnection(BuildConnectionString("master"));
         await masterConnection.OpenAsync();

         await using (var dropCommand = masterConnection.CreateCommand())
         {
            dropCommand.CommandText = $"""
               IF DB_ID(N'{databaseName}') IS NOT NULL
               BEGIN
                  ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                  DROP DATABASE [{databaseName}];
               END
               """;
            await dropCommand.ExecuteNonQueryAsync();
         }

         await using (var confirmCommand = masterConnection.CreateCommand())
         {
            confirmCommand.CommandText = "SELECT DB_ID(@dbName);";
            confirmCommand.Parameters.AddWithValue("@dbName", databaseName);
            var remaining = await confirmCommand.ExecuteScalarAsync();
            Assert.That(remaining, Is.EqualTo(DBNull.Value).Or.Null);
         }

         verifiedOwnedDatabases.Remove(databaseName);
      }

      private string BuildConnectionString(string databaseName) =>
         new SqlConnectionStringBuilder
         {
            DataSource = $@"(localdb)\{instanceName}",
            InitialCatalog = databaseName,
            IntegratedSecurity = true,
            Encrypt = false,
            TrustServerCertificate = true,
            Pooling = false,
            ConnectTimeout = 30
         }.ConnectionString;

      private static async Task<bool> ObjectExistsAsync(SqlConnection connection, string qualifiedName, string objectType)
      {
         await using var command = connection.CreateCommand();
         command.CommandText = "SELECT CASE WHEN OBJECT_ID(@name, @type) IS NULL THEN 0 ELSE 1 END;";
         command.Parameters.AddWithValue("@name", qualifiedName);
         command.Parameters.AddWithValue("@type", objectType);
         return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
      }

      private static async Task<IReadOnlyList<string>> ReadMigrationHistoryAsync(SqlConnection connection)
      {
         await using var command = connection.CreateCommand();
         command.CommandText = $"SELECT MigrationId FROM dbo.[{HistoryTableName}] ORDER BY MigrationId;";
         await using var reader = await command.ExecuteReaderAsync();
         var rows = new List<string>();
         while (await reader.ReadAsync())
            rows.Add(reader.GetString(0));
         return rows;
      }

      private static async Task<IReadOnlyList<string>> ReadUserTableNamesAsync(SqlConnection connection)
      {
         await using var command = connection.CreateCommand();
         command.CommandText = "SELECT name FROM sys.tables WHERE is_ms_shipped = 0 ORDER BY name;";
         await using var reader = await command.ExecuteReaderAsync();
         var names = new List<string>();
         while (await reader.ReadAsync())
            names.Add(reader.GetString(0));
         return names;
      }

      private static async Task<IReadOnlyList<(string Name, string TypeName, short MaxLength, byte Scale, bool IsNullable, bool IsIdentity, bool HasDefault)>> ReadTableColumnsAsync(
         SqlConnection connection,
         string tableName)
      {
         await using var command = connection.CreateCommand();
         command.CommandText = """
            SELECT
               c.name,
               t.name,
               c.max_length,
               c.scale,
               c.is_nullable,
               c.is_identity,
               CAST(CASE WHEN c.default_object_id = 0 THEN 0 ELSE 1 END AS bit)
            FROM sys.columns c
            INNER JOIN sys.types t ON c.user_type_id = t.user_type_id
            WHERE c.object_id = OBJECT_ID(@tableName, N'U')
            ORDER BY c.column_id;
            """;
         command.Parameters.AddWithValue("@tableName", $"dbo.{tableName}");
         await using var reader = await command.ExecuteReaderAsync();
         var columns = new List<(string, string, short, byte, bool, bool, bool)>();
         while (await reader.ReadAsync())
         {
            columns.Add((
               reader.GetString(0),
               reader.GetString(1),
               reader.GetInt16(2),
               reader.GetByte(3),
               reader.GetBoolean(4),
               reader.GetBoolean(5),
               reader.GetBoolean(6)));
         }
         return columns;
      }

      private static async Task<IReadOnlyList<(string Name, bool IsUnique, bool IsPrimaryKey, string KeyColumns)>> ReadTableIndexesAsync(
         SqlConnection connection,
         string tableName)
      {
         await using var command = connection.CreateCommand();
         command.CommandText = """
            SELECT
               i.name,
               i.is_unique,
               i.is_primary_key,
               STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal)
            FROM sys.indexes i
            INNER JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id AND ic.is_included_column = 0
            INNER JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
            WHERE i.object_id = OBJECT_ID(@tableName, N'U') AND i.name IS NOT NULL
            GROUP BY i.name, i.is_unique, i.is_primary_key
            ORDER BY i.name;
            """;
         command.Parameters.AddWithValue("@tableName", $"dbo.{tableName}");
         await using var reader = await command.ExecuteReaderAsync();
         var indexes = new List<(string, bool, bool, string)>();
         while (await reader.ReadAsync())
         {
            indexes.Add((
               reader.GetString(0),
               reader.GetBoolean(1),
               reader.GetBoolean(2),
               reader.GetString(3)));
         }
         return indexes;
      }

      private static async Task<IReadOnlyList<(string Name, string Column, string ReferencedTable, string ReferencedColumn, string OnDeleteAction)>> ReadForeignKeysAsync(
         SqlConnection connection,
         string tableName)
      {
         await using var command = connection.CreateCommand();
         command.CommandText = """
            SELECT
               fk.name,
               pc.name,
               rt.name,
               rc.name,
               fk.delete_referential_action_desc
            FROM sys.foreign_keys fk
            INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
            INNER JOIN sys.columns pc ON fkc.parent_object_id = pc.object_id AND fkc.parent_column_id = pc.column_id
            INNER JOIN sys.tables rt ON fkc.referenced_object_id = rt.object_id
            INNER JOIN sys.columns rc ON fkc.referenced_object_id = rc.object_id AND fkc.referenced_column_id = rc.column_id
            WHERE fk.parent_object_id = OBJECT_ID(@tableName, N'U')
            ORDER BY fk.name;
            """;
         command.Parameters.AddWithValue("@tableName", $"dbo.{tableName}");
         await using var reader = await command.ExecuteReaderAsync();
         var foreignKeys = new List<(string, string, string, string, string)>();
         while (await reader.ReadAsync())
         {
            foreignKeys.Add((
               reader.GetString(0),
               reader.GetString(1),
               reader.GetString(2),
               reader.GetString(3),
               reader.GetString(4)));
         }
         return foreignKeys;
      }

      private static async Task<IReadOnlyList<(string Name, string Definition, bool IsDisabled, bool IsNotTrusted)>> ReadCheckConstraintsAsync(
         SqlConnection connection,
         string tableName)
      {
         await using var command = connection.CreateCommand();
         command.CommandText = """
            SELECT
               cc.name,
               cc.definition,
               cc.is_disabled,
               cc.is_not_trusted
            FROM sys.check_constraints cc
            WHERE cc.parent_object_id = OBJECT_ID(@tableName, N'U')
            ORDER BY cc.name;
            """;
         command.Parameters.AddWithValue("@tableName", $"dbo.{tableName}");
         await using var reader = await command.ExecuteReaderAsync();
         var constraints = new List<(string, string, bool, bool)>();
         while (await reader.ReadAsync())
         {
            constraints.Add((
               reader.GetString(0),
               reader.GetString(1),
               reader.GetBoolean(2),
               reader.GetBoolean(3)));
         }
         return constraints;
      }

      private static IReadOnlyList<string> ListLocalDbInstances() =>
         RunSqlLocalDb("info")
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

      private static Dictionary<string, string> ParseLocalDbInfo(string output)
      {
         var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
         foreach (var line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
         {
            var separatorIndex = line.IndexOf(':');
            if (separatorIndex > 0)
            {
               var key = line[..separatorIndex].Trim();
               var value = line[(separatorIndex + 1)..].Trim();
               fields[key] = value;
            }
         }
         return fields;
      }

      private static string GetRequiredInfoField(IReadOnlyDictionary<string, string> fields, string key) =>
         fields.TryGetValue(key, out var value)
            ? value
            : throw new InvalidOperationException($"sqllocaldb info did not contain expected field '{key}'.");

      private static string RunSqlLocalDb(string arguments)
      {
         using var process = new Process
         {
            StartInfo = new ProcessStartInfo
            {
               FileName = "sqllocaldb",
               Arguments = arguments,
               RedirectStandardOutput = true,
               RedirectStandardError = true,
               UseShellExecute = false,
               CreateNoWindow = true
            }
         };

         if (!process.Start())
            throw new InvalidOperationException($"Failed to start sqllocaldb ({arguments}).");

         var stdoutTask = process.StandardOutput.ReadToEndAsync();
         var stderrTask = process.StandardError.ReadToEndAsync();

         if (!process.WaitForExit(60_000))
         {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"sqllocaldb timed out ({arguments}).");
         }

         var stdout = stdoutTask.GetAwaiter().GetResult();
         var stderr = stderrTask.GetAwaiter().GetResult();
         if (process.ExitCode != 0)
         {
            throw new InvalidOperationException(
               $"sqllocaldb {arguments} failed with exit code {process.ExitCode}. Output: {stdout} {stderr}".Trim());
         }

         return stdout;
      }

      private static void DeleteDirectoryWithRetry(string path)
      {
         for (var attempt = 1; attempt <= 6; attempt++)
         {
            if (!Directory.Exists(path))
               return;

            try
            {
               Directory.Delete(path, recursive: true);
               return;
            }
            catch (IOException) when (attempt < 6)
            {
               Thread.Sleep(250);
            }
            catch (UnauthorizedAccessException) when (attempt < 6)
            {
               Thread.Sleep(250);
            }
         }
      }

      private sealed record SeededQuizGraph(
         Guid CategoryId,
         Guid CourseId,
         int SectionId,
         CourseQuiz PrimaryQuiz,
         CourseQuiz SecondaryQuiz);

      private sealed class DisposableSqlDatabase : IAsyncDisposable
      {
         private readonly CourseQuizAttemptResultMigrationTests owner;
         private readonly DbContextOptions<CourseAppDbContext> options;

         public DisposableSqlDatabase(CourseQuizAttemptResultMigrationTests owner, string databaseName, string connectionString)
         {
            this.owner = owner;
            DatabaseName = databaseName;
            ConnectionString = connectionString;
            options = new DbContextOptionsBuilder<CourseAppDbContext>()
               .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable(HistoryTableName))
               .Options;
         }

         public string DatabaseName { get; }
         public string ConnectionString { get; }

         public CourseAppDbContext NewContext() => new(options);

         public async Task<SqlConnection> OpenConnectionAsync()
         {
            var connection = new SqlConnection(ConnectionString);
            await connection.OpenAsync();
            return connection;
         }

         public async Task MigrateToAsync(string targetMigration)
         {
            await using var context = NewContext();
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync(targetMigration);
         }

         public async ValueTask DisposeAsync()
         {
            await owner.DropVerifiedOwnedDatabaseAsync(DatabaseName);
         }
      }
   }
}
