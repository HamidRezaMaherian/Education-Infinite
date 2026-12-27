using System.Data.Common;
using System.Text.Json;
using Edu_Infinit.Course.Core.Aggregates.Category;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Interfaces;
using Edu_Infinite.Course.Infrastructure;
using Edu_Infinite.Course.Infrastructure.Commands;
using Edu_Infinite.Course.Infrastructure.Database;
using Edu_Infinite.Course.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Course.Infrastructure.Tests
{
   /// <summary>
   /// Disposable SQLite verification for <see cref="ILearnerCourseQuizQuery"/> / <see cref="LearnerCourseQuizQuery"/>.
   /// Each test runs against its own temporary SQLite file so every EF context opens an independent connection.
   /// </summary>
   public class LearnerCourseQuizQueryTests
   {
      private string databasePath = null!;
      private string connectionString = null!;
      private DbContextOptions<CourseAppDbContext> options = null!;

      private Guid categoryId;
      private Guid primaryCourseId;
      private int firstSectionId;
      private int secondSectionId;
      private int firstSectionQuizOneId;
      private int firstSectionQuizTwoId;
      private int secondSectionQuizOneId;

      private Guid secondaryCourseId;
      private int secondaryCourseSectionId;
      private int secondaryCourseQuizId;

      [SetUp]
      public async Task SetUp()
      {
         databasePath = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"learner-quiz-read-{Guid.NewGuid():N}.db");
         connectionString = new SqliteConnectionStringBuilder
         {
            DataSource = databasePath,
            Pooling = false
         }.ToString();
         options = new DbContextOptionsBuilder<CourseAppDbContext>()
            .UseSqlite(connectionString)
            .Options;

         await using var db = NewContext();
         await db.Database.EnsureCreatedAsync();

         var category = new CourseCategory(Guid.NewGuid(), "Synthetic Category", null);
         categoryId = category.Id;

         var primaryCourse = CreateDraftCourse(
            category.Id,
            "SENTINEL_PRIMARY_COURSE_NAME",
            "SENTINEL_PRIMARY_SHORT_DESC",
            "SENTINEL_PRIMARY_FULL_DESC",
            "SENTINEL_PRIMARY_INSTRUCTOR",
            731.49m);

         var firstSectionQuizOne = new CourseQuiz("Foundations Quiz One", new[]
         {
            new CourseQuizQuestion("Foundations Q1?", new[] { "Option A1", "Option B1", "Option C1" }, 1),
            new CourseQuizQuestion("Foundations Q2?", new[] { "Option D1", "Option E1" }, 0)
         });
         var firstSectionQuizTwo = new CourseQuiz("Ordered Mastery Quiz", new[]
         {
            new CourseQuizQuestion("Zeta first question?", new[] { "Zulu", "Alpha", "Mike", "Bravo" }, 3),
            new CourseQuizQuestion("Alpha second question?", new[] { "99", "01", "50" }, 0),
            new CourseQuizQuestion("Middle third question?", new[] { "True", "False" }, 1),
            new CourseQuizQuestion("Beta fourth question?", new[] { "Delta", "Charlie", "Echo", "Foxtrot", "Golf" }, 2)
         });

         primaryCourse.EditDraft(
            null,
            new CourseDraftSectionEdit(
               null,
               "SENTINEL_FIRST_SECTION_NAME",
               new CourseDocumentContent(0, "SENTINEL_DOCUMENT_TITLE", new Blob("https://example.invalid/notes.pdf")),
               firstSectionQuizOne,
               new CourseAssignment("SENTINEL_ASSIGNMENT_TITLE", "SENTINEL_ASSIGNMENT_INSTRUCTIONS")));
         primaryCourse.Sections.Single().AddQuiz(firstSectionQuizTwo);

         var secondSectionQuizOne = new CourseQuiz("SENTINEL_SECOND_SECTION_QUIZ_TITLE", new[]
         {
            new CourseQuizQuestion("SENTINEL_SECOND_SECTION_PROMPT?", new[] { "Sec2_Opt1", "Sec2_Opt2", "Sec2_Opt3" }, 2)
         });
         primaryCourse.EditDraft(
            null,
            new CourseDraftSectionEdit(
               null,
               "SENTINEL_SECOND_SECTION_NAME",
               Quiz: secondSectionQuizOne,
               Assignment: new CourseAssignment("Second Assignment", "Second section instructions.")));

         primaryCourse.Publish();

         var secondaryCourse = CreateDraftCourse(
            category.Id,
            "SENTINEL_OTHER_COURSE_NAME",
            "Other course summary",
            "Other course description",
            "other-synthetic-instructor",
            49.00m);
         var secondaryQuiz = new CourseQuiz("SENTINEL_OTHER_COURSE_QUIZ_TITLE", new[]
         {
            new CourseQuizQuestion("SENTINEL_OTHER_COURSE_PROMPT?", new[] { "Other_Opt1", "Other_Opt2" }, 1)
         });
         secondaryCourse.EditDraft(
            null,
            new CourseDraftSectionEdit(null, "Other Course Section", Quiz: secondaryQuiz));
         secondaryCourse.Publish();

         db.Categories.Add(category);
         db.Courses.AddRange(primaryCourse, secondaryCourse);
         await db.SaveChangesAsync();

         var orderedPrimarySections = primaryCourse.Sections.ToArray();
         primaryCourseId = primaryCourse.Id;
         firstSectionId = orderedPrimarySections[0].Id;
         secondSectionId = orderedPrimarySections[1].Id;
         firstSectionQuizOneId = firstSectionQuizOne.Id;
         firstSectionQuizTwoId = firstSectionQuizTwo.Id;
         secondSectionQuizOneId = secondSectionQuizOne.Id;

         secondaryCourseId = secondaryCourse.Id;
         secondaryCourseSectionId = secondaryCourse.Sections.Single().Id;
         secondaryCourseQuizId = secondaryQuiz.Id;
      }

      [TearDown]
      public void TearDown()
      {
         SqliteConnection.ClearAllPools();
         if (File.Exists(databasePath))
            File.Delete(databasePath);
      }

      private CourseAppDbContext NewContext(params IInterceptor[] interceptors)
      {
         var builder = new DbContextOptionsBuilder<CourseAppDbContext>().UseSqlite(connectionString);
         if (interceptors.Length > 0)
            builder.AddInterceptors(interceptors);

         return new CourseAppDbContext(builder.Options);
      }

      private async Task<LearnerCourseQuiz?> QueryInFreshContext(
         Guid courseId,
         int sectionId,
         int quizId,
         CancellationToken cancellationToken = default)
      {
         await using var db = NewContext();
         ILearnerCourseQuizQuery query = new LearnerCourseQuizQuery(db);
         return await query.GetAsync(courseId, sectionId, quizId, cancellationToken);
      }

      private static CourseDefinition CreateDraftCourse(
         Guid categoryId,
         string name,
         string shortDescription,
         string description,
         string instructorUserName,
         decimal fullPrice) =>
         CourseDefinition.CreateDraft(
            new CourseDraftDetails(
               name,
               shortDescription,
               description,
               fullPrice,
               new Blob("https://example.invalid/cover.png"),
               new Blob("https://example.invalid/intro.mp4"),
               categoryId,
               SkillLevel.BEGINNER),
            instructorUserName);

      [Test]
      public async Task AC01_Published_active_course_with_multiple_sections_and_quizzes_reads_selected_quiz_from_fresh_context_with_targeted_untracked_sql()
      {
         var recorder = new SqlCaptureInterceptor();
         LearnerCourseQuiz? firstQuiz;
         int trackedEntriesAfterFirstRead;
         await using (var db = NewContext(recorder))
         {
            ILearnerCourseQuizQuery query = new LearnerCourseQuizQuery(db);
            firstQuiz = await query.GetAsync(primaryCourseId, firstSectionId, firstSectionQuizOneId);
            trackedEntriesAfterFirstRead = db.ChangeTracker.Entries().Count();
         }

         var secondQuizInSameSection = await QueryInFreshContext(primaryCourseId, firstSectionId, firstSectionQuizTwoId);
         var quizInSecondSection = await QueryInFreshContext(primaryCourseId, secondSectionId, secondSectionQuizOneId);
         var quizInOtherCourse = await QueryInFreshContext(secondaryCourseId, secondaryCourseSectionId, secondaryCourseQuizId);

         Assert.Multiple(() =>
         {
            Assert.That(firstQuiz, Is.Not.Null);
            Assert.That(firstQuiz!.QuizId, Is.EqualTo(firstSectionQuizOneId));
            Assert.That(firstQuiz.Title, Is.EqualTo("Foundations Quiz One"));
            Assert.That(firstQuiz.Questions, Has.Count.EqualTo(2));
            Assert.That(firstQuiz.Questions[0].Prompt, Is.EqualTo("Foundations Q1?"));
            Assert.That(firstQuiz.Questions[0].Options, Is.EqualTo(new[] { "Option A1", "Option B1", "Option C1" }));
            Assert.That(firstQuiz.Questions[1].Prompt, Is.EqualTo("Foundations Q2?"));
            Assert.That(firstQuiz.Questions[1].Options, Is.EqualTo(new[] { "Option D1", "Option E1" }));

            Assert.That(secondQuizInSameSection, Is.Not.Null);
            Assert.That(secondQuizInSameSection!.QuizId, Is.EqualTo(firstSectionQuizTwoId));
            Assert.That(secondQuizInSameSection.Title, Is.EqualTo("Ordered Mastery Quiz"));
            Assert.That(secondQuizInSameSection.Questions, Has.Count.EqualTo(4));

            Assert.That(quizInSecondSection, Is.Not.Null);
            Assert.That(quizInSecondSection!.QuizId, Is.EqualTo(secondSectionQuizOneId));
            Assert.That(quizInSecondSection.Title, Is.EqualTo("SENTINEL_SECOND_SECTION_QUIZ_TITLE"));

            Assert.That(quizInOtherCourse, Is.Not.Null);
            Assert.That(quizInOtherCourse!.QuizId, Is.EqualTo(secondaryCourseQuizId));
            Assert.That(quizInOtherCourse.Title, Is.EqualTo("SENTINEL_OTHER_COURSE_QUIZ_TITLE"));

            // Targeted read-only SQL and zero entity tracking.
            Assert.That(trackedEntriesAfterFirstRead, Is.Zero);
            Assert.That(recorder.Commands, Has.Count.EqualTo(1));
            var sql = recorder.Commands.Single();
            Assert.That(sql, Does.Contain("FROM \"Quizzes\""));
            Assert.That(sql, Does.Contain("INNER JOIN \"Sections\""));
            Assert.That(sql, Does.Contain("INNER JOIN \"Courses\""));
            Assert.That(sql, Does.Not.Contain("Assignments"));
            Assert.That(sql, Does.Not.Contain("Contents"));
            Assert.That(sql, Does.Not.Contain("Comments"));
            Assert.That(sql, Does.Not.Contain("Rates"));
            Assert.That(sql, Does.Not.Contain("Categories"));
            Assert.That(sql, Does.Not.Contain("QuizAttemptResults"));
            Assert.That(sql, Does.Not.Contain("ShortDescription"));
            Assert.That(sql, Does.Not.Contain("MainImage"));
            Assert.That(sql, Does.Not.Contain("IntroVideo"));
         });
      }

      [Test]
      public async Task AC02_Empty_or_nonpositive_ids_are_rejected_without_querying_the_database()
      {
         var recorder = new SqlCaptureInterceptor();
         await using var db = NewContext(recorder);
         ILearnerCourseQuizQuery query = new LearnerCourseQuizQuery(db);

         var emptyCourse = await query.GetAsync(Guid.Empty, firstSectionId, firstSectionQuizOneId);
         var zeroSection = await query.GetAsync(primaryCourseId, 0, firstSectionQuizOneId);
         var negativeSection = await query.GetAsync(primaryCourseId, -1, firstSectionQuizOneId);
         var minSection = await query.GetAsync(primaryCourseId, int.MinValue, firstSectionQuizOneId);
         var zeroQuiz = await query.GetAsync(primaryCourseId, firstSectionId, 0);
         var negativeQuiz = await query.GetAsync(primaryCourseId, firstSectionId, -1);
         var minQuiz = await query.GetAsync(primaryCourseId, firstSectionId, int.MinValue);
         var allInvalid = await query.GetAsync(Guid.Empty, 0, -42);

         Assert.Multiple(() =>
         {
            Assert.That(emptyCourse, Is.Null);
            Assert.That(zeroSection, Is.Null);
            Assert.That(negativeSection, Is.Null);
            Assert.That(minSection, Is.Null);
            Assert.That(zeroQuiz, Is.Null);
            Assert.That(negativeQuiz, Is.Null);
            Assert.That(minQuiz, Is.Null);
            Assert.That(allInvalid, Is.Null);
            Assert.That(recorder.Commands, Is.Empty);
         });
      }

      [Test]
      public async Task AC02_Missing_records_and_mismatched_parent_ids_across_sections_and_courses_are_rejected()
      {
         var missingCourse = await QueryInFreshContext(Guid.NewGuid(), firstSectionId, firstSectionQuizOneId);
         var missingSection = await QueryInFreshContext(primaryCourseId, 999_999, firstSectionQuizOneId);
         var missingQuiz = await QueryInFreshContext(primaryCourseId, firstSectionId, 999_999);
         var allMissing = await QueryInFreshContext(Guid.NewGuid(), 888_888, 999_999);

         // Quiz exists in same course, different section.
         var quizFromSecondSectionReadViaFirst = await QueryInFreshContext(primaryCourseId, firstSectionId, secondSectionQuizOneId);
         var quizFromFirstSectionReadViaSecond = await QueryInFreshContext(primaryCourseId, secondSectionId, firstSectionQuizOneId);
         var secondQuizFromFirstSectionReadViaSecond = await QueryInFreshContext(primaryCourseId, secondSectionId, firstSectionQuizTwoId);

         // Quiz or section belongs to a different published active course.
         var otherCourseQuizWithPrimaryCourseAndSection = await QueryInFreshContext(primaryCourseId, firstSectionId, secondaryCourseQuizId);
         var otherCourseSectionAndQuizWithPrimaryCourse = await QueryInFreshContext(primaryCourseId, secondaryCourseSectionId, secondaryCourseQuizId);
         var primarySectionAndQuizWithOtherCourse = await QueryInFreshContext(secondaryCourseId, firstSectionId, firstSectionQuizOneId);
         var primaryQuizWithOtherCourseAndSection = await QueryInFreshContext(secondaryCourseId, secondaryCourseSectionId, firstSectionQuizOneId);

         Assert.Multiple(() =>
         {
            Assert.That(missingCourse, Is.Null);
            Assert.That(missingSection, Is.Null);
            Assert.That(missingQuiz, Is.Null);
            Assert.That(allMissing, Is.Null);

            Assert.That(quizFromSecondSectionReadViaFirst, Is.Null);
            Assert.That(quizFromFirstSectionReadViaSecond, Is.Null);
            Assert.That(secondQuizFromFirstSectionReadViaSecond, Is.Null);

            Assert.That(otherCourseQuizWithPrimaryCourseAndSection, Is.Null);
            Assert.That(otherCourseSectionAndQuizWithPrimaryCourse, Is.Null);
            Assert.That(primarySectionAndQuizWithOtherCourse, Is.Null);
            Assert.That(primaryQuizWithOtherCourseAndSection, Is.Null);
         });
      }

      [Test]
      public async Task AC02_Draft_course_quiz_is_rejected_until_published()
      {
         Guid draftCourseId;
         int draftSectionId;
         int draftQuizId;

         await using (var setupDb = NewContext())
         {
            var draft = CreateDraftCourse(
               categoryId,
               "Unpublished Draft Course",
               "Draft summary",
               "Draft description",
               "draft-instructor",
               0m);
            var draftQuiz = new CourseQuiz("Draft Quiz", new[]
            {
               new CourseQuizQuestion("Draft prompt?", new[] { "Draft A", "Draft B" }, 1)
            });
            draft.EditDraft(null, new CourseDraftSectionEdit(null, "Draft Section", Quiz: draftQuiz));

            setupDb.Courses.Add(draft);
            await setupDb.SaveChangesAsync();

            draftCourseId = draft.Id;
            draftSectionId = draft.Sections.Single().Id;
            draftQuizId = draftQuiz.Id;
         }

         var whileDraft = await QueryInFreshContext(draftCourseId, draftSectionId, draftQuizId);

         await using (var publishDb = NewContext())
         {
            var handler = new CourseDraftCommandHandler(new CourseRepository(publishDb));
            var published = await handler.Handle(new PublishCourseDraft(draftCourseId), CancellationToken.None);
            Assert.That(published, Is.True);
         }

         var afterPublish = await QueryInFreshContext(draftCourseId, draftSectionId, draftQuizId);

         Assert.Multiple(() =>
         {
            Assert.That(whileDraft, Is.Null);
            Assert.That(afterPublish, Is.Not.Null);
            Assert.That(afterPublish!.QuizId, Is.EqualTo(draftQuizId));
            Assert.That(afterPublish.Title, Is.EqualTo("Draft Quiz"));
         });
      }

      [Test]
      public async Task AC02_Inactive_course_section_or_quiz_is_rejected_at_each_level_while_active_siblings_remain_visible()
      {
         // 1. Inactive quiz level
         await using (var db = NewContext())
         {
            var quiz = await db.Set<CourseQuiz>().SingleAsync(i => i.Id == firstSectionQuizOneId);
            quiz.IsActive = false;
            await db.SaveChangesAsync();
         }

         var inactiveQuizRead = await QueryInFreshContext(primaryCourseId, firstSectionId, firstSectionQuizOneId);
         var activeSiblingQuizRead = await QueryInFreshContext(primaryCourseId, firstSectionId, firstSectionQuizTwoId);

         // 2. Inactive section level
         await using (var db = NewContext())
         {
            var section = await db.Sections.SingleAsync(i => i.Id == firstSectionId);
            section.IsActive = false;
            await db.SaveChangesAsync();
         }

         var activeQuizUnderInactiveSectionRead = await QueryInFreshContext(primaryCourseId, firstSectionId, firstSectionQuizTwoId);
         var activeSiblingSectionQuizRead = await QueryInFreshContext(primaryCourseId, secondSectionId, secondSectionQuizOneId);

         // 3. Inactive course level
         await using (var db = NewContext())
         {
            var course = await db.Courses.SingleAsync(i => i.Id == primaryCourseId);
            course.IsActive = false;
            await db.SaveChangesAsync();
         }

         var activeQuizUnderInactiveCourseRead = await QueryInFreshContext(primaryCourseId, secondSectionId, secondSectionQuizOneId);
         var activeOtherCourseQuizRead = await QueryInFreshContext(secondaryCourseId, secondaryCourseSectionId, secondaryCourseQuizId);

         Assert.Multiple(() =>
         {
            Assert.That(inactiveQuizRead, Is.Null);
            Assert.That(activeSiblingQuizRead, Is.Not.Null);
            Assert.That(activeSiblingQuizRead!.QuizId, Is.EqualTo(firstSectionQuizTwoId));

            Assert.That(activeQuizUnderInactiveSectionRead, Is.Null);
            Assert.That(activeSiblingSectionQuizRead, Is.Not.Null);
            Assert.That(activeSiblingSectionQuizRead!.QuizId, Is.EqualTo(secondSectionQuizOneId));

            Assert.That(activeQuizUnderInactiveCourseRead, Is.Null);
            Assert.That(activeOtherCourseQuizRead, Is.Not.Null);
            Assert.That(activeOtherCourseQuizRead!.QuizId, Is.EqualTo(secondaryCourseQuizId));
         });
      }

      [Test]
      public async Task AC02_Soft_deleted_course_section_or_quiz_is_rejected_via_local_IsDelete_shadow_property_filtering()
      {
         // 1. Soft-delete quiz via shadow property
         await using (var db = NewContext())
         {
            var quiz = await db.Set<CourseQuiz>().SingleAsync(i => i.Id == firstSectionQuizOneId);
            db.Entry(quiz).Property<bool>("IsDelete").CurrentValue = true;
            await db.SaveChangesAsync();
         }

         bool rawQuizStillReturnedWithoutLocalFilter;
         await using (var verifyGlobalFilterDb = NewContext())
         {
            // Confirms CourseAppDbContext global filters do not filter CourseQuiz, proving local filtering is required.
            rawQuizStillReturnedWithoutLocalFilter = await verifyGlobalFilterDb.Set<CourseQuiz>()
               .AsNoTracking()
               .AnyAsync(i => i.Id == firstSectionQuizOneId);
         }

         var deletedQuizRead = await QueryInFreshContext(primaryCourseId, firstSectionId, firstSectionQuizOneId);
         var nonDeletedSiblingQuizRead = await QueryInFreshContext(primaryCourseId, firstSectionId, firstSectionQuizTwoId);

         // 2. Soft-delete section via shadow property
         await using (var db = NewContext())
         {
            var section = await db.Sections.SingleAsync(i => i.Id == firstSectionId);
            db.Entry(section).Property<bool>("IsDelete").CurrentValue = true;
            await db.SaveChangesAsync();
         }

         bool rawSectionStillReturnedWithoutLocalFilter;
         await using (var verifyGlobalFilterDb = NewContext())
         {
            rawSectionStillReturnedWithoutLocalFilter = await verifyGlobalFilterDb.Sections
               .AsNoTracking()
               .AnyAsync(i => i.Id == firstSectionId);
         }

         var quizUnderDeletedSectionRead = await QueryInFreshContext(primaryCourseId, firstSectionId, firstSectionQuizTwoId);
         var nonDeletedSiblingSectionQuizRead = await QueryInFreshContext(primaryCourseId, secondSectionId, secondSectionQuizOneId);

         // 3. Soft-delete course via shadow property
         await using (var db = NewContext())
         {
            var course = await db.Courses.SingleAsync(i => i.Id == primaryCourseId);
            db.Entry(course).Property<bool>("IsDelete").CurrentValue = true;
            await db.SaveChangesAsync();
         }

         bool rawCourseStillReturnedWithoutLocalFilter;
         await using (var verifyGlobalFilterDb = NewContext())
         {
            rawCourseStillReturnedWithoutLocalFilter = await verifyGlobalFilterDb.Courses
               .AsNoTracking()
               .AnyAsync(i => i.Id == primaryCourseId);
         }

         var quizUnderDeletedCourseRead = await QueryInFreshContext(primaryCourseId, secondSectionId, secondSectionQuizOneId);
         var nonDeletedOtherCourseQuizRead = await QueryInFreshContext(secondaryCourseId, secondaryCourseSectionId, secondaryCourseQuizId);

         Assert.Multiple(() =>
         {
            Assert.That(rawQuizStillReturnedWithoutLocalFilter, Is.True);
            Assert.That(rawSectionStillReturnedWithoutLocalFilter, Is.True);
            Assert.That(rawCourseStillReturnedWithoutLocalFilter, Is.True);

            Assert.That(deletedQuizRead, Is.Null);
            Assert.That(nonDeletedSiblingQuizRead, Is.Not.Null);
            Assert.That(nonDeletedSiblingQuizRead!.QuizId, Is.EqualTo(firstSectionQuizTwoId));

            Assert.That(quizUnderDeletedSectionRead, Is.Null);
            Assert.That(nonDeletedSiblingSectionQuizRead, Is.Not.Null);
            Assert.That(nonDeletedSiblingSectionQuizRead!.QuizId, Is.EqualTo(secondSectionQuizOneId));

            Assert.That(quizUnderDeletedCourseRead, Is.Null);
            Assert.That(nonDeletedOtherCourseQuizRead, Is.Not.Null);
            Assert.That(nonDeletedOtherCourseQuizRead!.QuizId, Is.EqualTo(secondaryCourseQuizId));
         });
      }

      [Test]
      public async Task AC03_Serialized_read_model_contains_only_allowed_fields_and_exposes_no_correct_option_index_answer_key_or_unrelated_data()
      {
         int targetQuizId;
         await using (var setupDb = NewContext())
         {
            var section = await setupDb.Sections.SingleAsync(i => i.Id == firstSectionId);
            var distinctTargetQuiz = new CourseQuiz("Distinct Serialization Quiz", new[]
            {
               new CourseQuizQuestion(
                  "First distinct learner prompt?",
                  new[]
                  {
                     "OptAlpha", "OptBravo", "OptCharlie", "OptDelta", "OptEcho", "OptFoxtrot",
                     "OptGolf", "OptHotel", "OptIndia", "OptJuliet", "OptKilo", "OptLima"
                  },
                  correctOptionIndex: 9),
               new CourseQuizQuestion(
                  "Second distinct learner prompt?",
                  new[]
                  {
                     "ChoiceAlpha", "ChoiceBravo", "ChoiceCharlie", "ChoiceDelta", "ChoiceEcho", "ChoiceFoxtrot",
                     "ChoiceGolf", "ChoiceHotel", "ChoiceIndia", "ChoiceJuliet", "ChoiceKilo", "ChoiceLima"
                  },
                  correctOptionIndex: 11)
            });
            section.AddQuiz(distinctTargetQuiz);
            await setupDb.SaveChangesAsync();
            targetQuizId = distinctTargetQuiz.Id;
         }

         Assert.That(targetQuizId, Is.LessThan(9), "Target quiz ID must be distinct from CorrectOptionIndex test values 9 and 11.");

         var readModel = await QueryInFreshContext(primaryCourseId, firstSectionId, targetQuizId);
         Assert.That(readModel, Is.Not.Null);

         var defaultJson = JsonSerializer.Serialize(readModel);
         var webJson = JsonSerializer.Serialize(readModel, new JsonSerializerOptions(JsonSerializerDefaults.Web));

         using var defaultDoc = JsonDocument.Parse(defaultJson);
         using var webDoc = JsonDocument.Parse(webJson);

         Assert.Multiple(() =>
         {
            // Structural verification of allowed JSON properties (PascalCase default).
            var rootProps = defaultDoc.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
            Assert.That(rootProps, Is.EqualTo(new[] { "Questions", "QuizId", "Title" }));
            Assert.That(defaultDoc.RootElement.GetProperty("QuizId").GetInt32(), Is.EqualTo(targetQuizId));
            Assert.That(defaultDoc.RootElement.GetProperty("Title").GetString(), Is.EqualTo("Distinct Serialization Quiz"));

            var jsonQuestions = defaultDoc.RootElement.GetProperty("Questions");
            Assert.That(jsonQuestions.GetArrayLength(), Is.EqualTo(2));
            foreach (var questionElement in jsonQuestions.EnumerateArray())
            {
               var questionProps = questionElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
               Assert.That(questionProps, Is.EqualTo(new[] { "Options", "Prompt" }));
               Assert.That(questionElement.GetProperty("Options").EnumerateArray().Select(o => o.ValueKind),
                  Is.All.EqualTo(JsonValueKind.String));
            }

            // Structural verification of allowed JSON properties (camelCase Web options).
            var webRootProps = webDoc.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
            Assert.That(webRootProps, Is.EqualTo(new[] { "questions", "quizId", "title" }));
            foreach (var questionElement in webDoc.RootElement.GetProperty("questions").EnumerateArray())
            {
               var questionProps = questionElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
               Assert.That(questionProps, Is.EqualTo(new[] { "options", "prompt" }));
            }

            // Distinct value verification: CorrectOptionIndex values (9 and 11) and answer-key property names never appear.
            foreach (var json in new[] { defaultJson, webJson })
            {
               Assert.That(json, Does.Not.Contain("9"));
               Assert.That(json, Does.Not.Contain("11"));
               Assert.That(json, Does.Not.Contain("CorrectOptionIndex").IgnoreCase);
               Assert.That(json, Does.Not.Contain("CorrectOption").IgnoreCase);
               Assert.That(json, Does.Not.Contain("Answer").IgnoreCase);
               Assert.That(json, Does.Not.Contain("SectionId").IgnoreCase);
               Assert.That(json, Does.Not.Contain("CourseId").IgnoreCase);
               Assert.That(json, Does.Not.Contain("DefinitionId").IgnoreCase);
               Assert.That(json, Does.Not.Contain("IsActive").IgnoreCase);
               Assert.That(json, Does.Not.Contain("IsDelete").IgnoreCase);
               Assert.That(json, Does.Not.Contain("IsDraft").IgnoreCase);
               Assert.That(json, Does.Not.Contain("CreatedDateTime").IgnoreCase);
               Assert.That(json, Does.Not.Contain("Events").IgnoreCase);

               // Unrelated course, section, sibling quiz, other-section quiz, other-course quiz, assignment and media data never appear.
               Assert.That(json, Does.Not.Contain("SENTINEL_PRIMARY_COURSE_NAME"));
               Assert.That(json, Does.Not.Contain("SENTINEL_PRIMARY_SHORT_DESC"));
               Assert.That(json, Does.Not.Contain("SENTINEL_PRIMARY_FULL_DESC"));
               Assert.That(json, Does.Not.Contain("SENTINEL_PRIMARY_INSTRUCTOR"));
               Assert.That(json, Does.Not.Contain("731.49"));
               Assert.That(json, Does.Not.Contain("SENTINEL_FIRST_SECTION_NAME"));
               Assert.That(json, Does.Not.Contain("SENTINEL_SECOND_SECTION_NAME"));
               Assert.That(json, Does.Not.Contain("Foundations Quiz One"));
               Assert.That(json, Does.Not.Contain("Foundations Q1?"));
               Assert.That(json, Does.Not.Contain("Ordered Mastery Quiz"));
               Assert.That(json, Does.Not.Contain("SENTINEL_SECOND_SECTION_QUIZ_TITLE"));
               Assert.That(json, Does.Not.Contain("SENTINEL_SECOND_SECTION_PROMPT"));
               Assert.That(json, Does.Not.Contain("SENTINEL_OTHER_COURSE_NAME"));
               Assert.That(json, Does.Not.Contain("SENTINEL_OTHER_COURSE_QUIZ_TITLE"));
               Assert.That(json, Does.Not.Contain("SENTINEL_OTHER_COURSE_PROMPT"));
               Assert.That(json, Does.Not.Contain("SENTINEL_DOCUMENT_TITLE"));
               Assert.That(json, Does.Not.Contain("SENTINEL_ASSIGNMENT_TITLE"));
               Assert.That(json, Does.Not.Contain("SENTINEL_ASSIGNMENT_INSTRUCTIONS"));
            }
         });
      }

      [Test]
      public async Task AC04_Question_and_zero_based_option_order_after_reload_aligns_exactly_with_authoritative_CourseQuiz_Score()
      {
         var learnerQuiz = await QueryInFreshContext(primaryCourseId, firstSectionId, firstSectionQuizTwoId);
         Assert.That(learnerQuiz, Is.Not.Null);

         CourseQuiz authoritativeQuiz;
         await using (var domainDb = NewContext())
         {
            authoritativeQuiz = await domainDb.Set<CourseQuiz>()
               .AsNoTracking()
               .SingleAsync(i => i.Id == firstSectionQuizTwoId);
         }

         Assert.Multiple(() =>
         {
            Assert.That(learnerQuiz!.Questions.Select(q => q.Prompt), Is.EqualTo(new[]
            {
               "Zeta first question?",
               "Alpha second question?",
               "Middle third question?",
               "Beta fourth question?"
            }));
            Assert.That(learnerQuiz.Questions[0].Options, Is.EqualTo(new[] { "Zulu", "Alpha", "Mike", "Bravo" }));
            Assert.That(learnerQuiz.Questions[1].Options, Is.EqualTo(new[] { "99", "01", "50" }));
            Assert.That(learnerQuiz.Questions[2].Options, Is.EqualTo(new[] { "True", "False" }));
            Assert.That(learnerQuiz.Questions[3].Options, Is.EqualTo(new[] { "Delta", "Charlie", "Echo", "Foxtrot", "Golf" }));
         });

         // Keep the answer key strictly inside the test and map learner-visible option texts to zero-based positions.
         var intendedAnswerTexts = new[] { "Bravo", "99", "False", "Echo" };
         var derivedZeroBasedSelections = learnerQuiz!.Questions
            .Select((question, index) => question.Options.ToList().IndexOf(intendedAnswerTexts[index]))
            .ToArray();

         var fullScore = authoritativeQuiz.Score(derivedZeroBasedSelections);
         var threeOfFourScore = authoritativeQuiz.Score(new[] { 3, 0, 0, 2 });
         var twoOfFourScore = authoritativeQuiz.Score(new[] { 3, 1, 0, 2 });
         var oneOfFourScore = authoritativeQuiz.Score(new[] { 0, 1, 0, 2 });
         var zeroScore = authoritativeQuiz.Score(new[] { 0, 1, 0, 0 });
         var reversedQuestionSelectionsScore = authoritativeQuiz.Score(derivedZeroBasedSelections.Reverse().ToArray());

         Assert.Multiple(() =>
         {
            Assert.That(derivedZeroBasedSelections, Is.EqualTo(new[] { 3, 0, 1, 2 }));
            Assert.That(fullScore, Is.EqualTo(new CourseQuizScore(4, 4)));
            Assert.That(fullScore.Score, Is.EqualTo(100.00m));

            Assert.That(threeOfFourScore, Is.EqualTo(new CourseQuizScore(4, 3)));
            Assert.That(threeOfFourScore.Score, Is.EqualTo(75.00m));

            Assert.That(twoOfFourScore, Is.EqualTo(new CourseQuizScore(4, 2)));
            Assert.That(twoOfFourScore.Score, Is.EqualTo(50.00m));

            Assert.That(oneOfFourScore, Is.EqualTo(new CourseQuizScore(4, 1)));
            Assert.That(oneOfFourScore.Score, Is.EqualTo(25.00m));

            Assert.That(zeroScore, Is.EqualTo(new CourseQuizScore(4, 0)));
            Assert.That(zeroScore.Score, Is.EqualTo(0.00m));

            Assert.That(reversedQuestionSelectionsScore, Is.EqualTo(new CourseQuizScore(4, 0)));
         });
      }

      [Test]
      public async Task AC04_Draft_edited_then_published_quiz_preserves_updated_question_and_option_order_for_scoring()
      {
         Guid courseId;
         int sectionId;
         int quizId;

         await using (var setupDb = NewContext())
         {
            var draft = CreateDraftCourse(
               categoryId,
               "Editable Draft Quiz Course",
               "Summary",
               "Description",
               "instructor",
               0m);
            var initialQuiz = new CourseQuiz("Initial Order", new[]
            {
               new CourseQuizQuestion("Initial Q1?", new[] { "A", "B" }, 0),
               new CourseQuizQuestion("Initial Q2?", new[] { "C", "D" }, 1)
            });
            draft.EditDraft(null, new CourseDraftSectionEdit(null, "Editable Section", Quiz: initialQuiz));
            setupDb.Courses.Add(draft);
            await setupDb.SaveChangesAsync();

            courseId = draft.Id;
            sectionId = draft.Sections.Single().Id;
            quizId = initialQuiz.Id;
         }

         await using (var editDb = NewContext())
         {
            var handler = new CourseDraftCommandHandler(new CourseRepository(editDb));
            var reorderedQuiz = new CourseQuiz("Published Reordered Quiz", new[]
            {
               new CourseQuizQuestion("Third becomes first?", new[] { "Omega", "Delta", "Alpha" }, 2),
               new CourseQuizQuestion("First becomes second?", new[] { "West", "North", "East", "South" }, 1),
               new CourseQuizQuestion("Second becomes third?", new[] { "No", "Yes" }, 0)
            })
            { Id = quizId };

            Assert.That(await handler.Handle(
               new EditCourseDraft(courseId, Section: new CourseDraftSectionEdit(sectionId, "Editable Section", Quiz: reorderedQuiz)),
               CancellationToken.None), Is.True);
            Assert.That(await handler.Handle(new PublishCourseDraft(courseId), CancellationToken.None), Is.True);
         }

         var learnerQuiz = await QueryInFreshContext(courseId, sectionId, quizId);
         CourseQuiz reloadedAuthoritative;
         await using (var domainDb = NewContext())
         {
            reloadedAuthoritative = await domainDb.Set<CourseQuiz>().AsNoTracking().SingleAsync(i => i.Id == quizId);
         }

         Assert.Multiple(() =>
         {
            Assert.That(learnerQuiz, Is.Not.Null);
            Assert.That(learnerQuiz!.Title, Is.EqualTo("Published Reordered Quiz"));
            Assert.That(learnerQuiz.Questions.Select(q => q.Prompt), Is.EqualTo(new[]
            {
               "Third becomes first?",
               "First becomes second?",
               "Second becomes third?"
            }));
            Assert.That(learnerQuiz.Questions[0].Options, Is.EqualTo(new[] { "Omega", "Delta", "Alpha" }));
            Assert.That(learnerQuiz.Questions[1].Options, Is.EqualTo(new[] { "West", "North", "East", "South" }));
            Assert.That(learnerQuiz.Questions[2].Options, Is.EqualTo(new[] { "No", "Yes" }));

            Assert.That(reloadedAuthoritative.Score(new[] { 2, 1, 0 }), Is.EqualTo(new CourseQuizScore(3, 3)));
            Assert.That(reloadedAuthoritative.Score(new[] { 2, 1, 1 }).Score, Is.EqualTo(66.67m));
            Assert.That(reloadedAuthoritative.Score(new[] { 0, 0, 1 }).Score, Is.EqualTo(0.00m));
         });
      }

      [Test]
      public async Task Query_respects_cancellation_ignores_uncommitted_tracked_state_and_is_registered_by_RegisterCourseApp()
      {
         using var cancelled = new CancellationTokenSource();
         cancelled.Cancel();

         await using (var db = NewContext())
         {
            ILearnerCourseQuizQuery query = new LearnerCourseQuizQuery(db);
            Assert.ThrowsAsync<OperationCanceledException>(() =>
               query.GetAsync(primaryCourseId, firstSectionId, firstSectionQuizOneId, cancelled.Token));
            Assert.ThrowsAsync<OperationCanceledException>(() =>
               query.GetAsync(Guid.Empty, 0, 0, cancelled.Token));
         }

         // Uncommitted tracked mutation on the same DbContext must not alter read-only database query results.
         await using (var dirtyContext = NewContext())
         {
            var trackedQuiz = await dirtyContext.Set<CourseQuiz>().SingleAsync(i => i.Id == firstSectionQuizOneId);
            trackedQuiz.IsActive = false;

            ILearnerCourseQuizQuery query = new LearnerCourseQuizQuery(dirtyContext);
            var persistedView = await query.GetAsync(primaryCourseId, firstSectionId, firstSectionQuizOneId);
            Assert.That(persistedView, Is.Not.Null);
            Assert.That(persistedView!.QuizId, Is.EqualTo(firstSectionQuizOneId));
         }

         // Verify RegisterCourseApp registers ILearnerCourseQuizQuery as Scoped and resolves against disposable SQLite.
         var services = new ServiceCollection();
         services.AddSingleton<IConfiguration>(new EmptyConfiguration());
         services.RegisterCourseApp();

         var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(ILearnerCourseQuizQuery));
         Assert.That(descriptor, Is.Not.Null);
         Assert.That(descriptor!.Lifetime, Is.EqualTo(ServiceLifetime.Scoped));
         Assert.That(descriptor.ImplementationType, Is.EqualTo(typeof(LearnerCourseQuizQuery)));

         services.RemoveAll<DbContextOptions<CourseAppDbContext>>();
         services.RemoveAll<CourseAppDbContext>();
         services.AddDbContext<CourseAppDbContext>(builder => builder.UseSqlite(connectionString));

         await using var provider = services.BuildServiceProvider();
         await using var scope = provider.CreateAsyncScope();
         var resolvedQuery = scope.ServiceProvider.GetRequiredService<ILearnerCourseQuizQuery>();
         var resolvedResult = await resolvedQuery.GetAsync(primaryCourseId, firstSectionId, firstSectionQuizOneId);

         Assert.That(resolvedResult, Is.Not.Null);
         Assert.That(resolvedResult!.QuizId, Is.EqualTo(firstSectionQuizOneId));
      }

      private sealed class SqlCaptureInterceptor : DbCommandInterceptor
      {
         public List<string> Commands { get; } = new();

         public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
         {
            Commands.Add(command.CommandText);
            return base.ReaderExecuting(command, eventData, result);
         }

         public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
         {
            Commands.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
         }
      }

      private sealed class EmptyConfiguration : IConfiguration
      {
         public string? this[string key]
         {
            get => null;
            set { }
         }

         public IEnumerable<IConfigurationSection> GetChildren() => Array.Empty<IConfigurationSection>();
         public Microsoft.Extensions.Primitives.IChangeToken GetReloadToken() => throw new NotSupportedException();
         public IConfigurationSection GetSection(string key) => new EmptyConfigurationSection(key);
      }

      private sealed class EmptyConfigurationSection(string key) : IConfigurationSection
      {
         public string? this[string childKey]
         {
            get => null;
            set { }
         }

         public string Key => key;
         public string Path => key;

         public string? Value
         {
            get => null;
            set { }
         }

         public IEnumerable<IConfigurationSection> GetChildren() => Array.Empty<IConfigurationSection>();
         public Microsoft.Extensions.Primitives.IChangeToken GetReloadToken() => throw new NotSupportedException();
         public IConfigurationSection GetSection(string childKey) => new EmptyConfigurationSection($"{key}:{childKey}");
      }
   }
}
