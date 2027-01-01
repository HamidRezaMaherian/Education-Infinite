using System.Collections.Concurrent;
using System.Data.Common;
using Edu_Infinit.Course.Core.Aggregates.Category;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Infrastructure.Database;
using Edu_Infinite.Course.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Course.Infrastructure.Tests;

public class LearnerCourseProgressTests
{
   private const string Learner = "synthetic-learner";
   private SqliteConnection _anchor = null!;
   private DbContextOptions<CourseAppDbContext> _options = null!;
   private Guid _courseId, _otherCourseId, _draftId, _inactiveCourseId;
   private int _lessonId, _videoId, _hiddenLessonId, _hiddenSectionLessonId, _foreignLessonId, _draftLessonId, _inactiveCourseLessonId;

   [SetUp]
   public async Task CreateDatabase()
   {
      var connectionString = new SqliteConnectionStringBuilder
      {
         DataSource = $"progress-{Guid.NewGuid():N}", Mode = SqliteOpenMode.Memory,
         Cache = SqliteCacheMode.Shared, Pooling = false, DefaultTimeout = 10
      }.ToString();
      _anchor = new SqliteConnection(connectionString);
      await _anchor.OpenAsync();
      _options = new DbContextOptionsBuilder<CourseAppDbContext>().UseSqlite(connectionString).Options;
      await using var db = new CourseAppDbContext(_options);
      await db.Database.EnsureCreatedAsync();
      var category = new CourseCategory(Guid.NewGuid(), "Synthetic category", null);
      var course = Course(category.Id);
      var section = new CourseSection("Active lessons");
      var document = Document();
      var video = new CourseVideoContent(0, "Video", new Blob("https://example.invalid/lesson.mp4"), 1);
      var hidden = Document();
      hidden.IsActive = false;
      section.AddContent(document);
      section.AddContent(video);
      section.AddContent(hidden);
      section.AddAssignment(new CourseAssignment("Exercise", "Instructions"));
      var hiddenSection = new CourseSection("Hidden section") { IsActive = false };
      var hiddenSectionLesson = Document();
      hiddenSection.AddContent(hiddenSectionLesson);
      course.AddSection(section);
      course.AddSection(hiddenSection);

      var other = Course(category.Id);
      var foreign = AddLesson(other);
      var draft = Course(category.Id, draft: true);
      var draftLesson = AddLesson(draft);
      var inactive = Course(category.Id);
      inactive.IsActive = false;
      var inactiveLesson = AddLesson(inactive);
      db.Categories.Add(category);
      db.Courses.AddRange(course, other, draft, inactive);
      await db.SaveChangesAsync();

      (_courseId, _otherCourseId, _draftId, _inactiveCourseId) = (course.Id, other.Id, draft.Id, inactive.Id);
      (_lessonId, _videoId, _hiddenLessonId, _hiddenSectionLessonId, _foreignLessonId, _draftLessonId, _inactiveCourseLessonId)
         = (document.Id, video.Id, hidden.Id, hiddenSectionLesson.Id, foreign.Id, draftLesson.Id, inactiveLesson.Id);
   }

   [TearDown]
   public async Task CloseDatabase() => await _anchor.DisposeAsync();

   [Test]
   public async Task Completion_round_trips_and_duplicate_requests_do_not_increment_progress()
   {
      Assert.That(await Complete(Learner, _courseId, _lessonId), Is.True);
      Assert.That(await Complete(Learner, _courseId, _lessonId), Is.False);
      Assert.That(await Progress(Learner, _courseId), Is.EqualTo(new CourseProgressSummary(1, 2)));
      Assert.That((await Progress(Learner, _courseId)).Percentage, Is.EqualTo(50m));
      Assert.That(await Progress(Learner, _otherCourseId), Is.EqualTo(new CourseProgressSummary(0, 1)));
      Assert.That(await Progress("Synthetic-learner", _courseId), Is.EqualTo(new CourseProgressSummary(0, 2)));

      Assert.That(await Complete("Synthetic-learner", _courseId, _lessonId), Is.True);
      Assert.That(await Complete(Learner, _courseId, _videoId), Is.True);
      Assert.That((await Progress(Learner, _courseId)).Percentage, Is.EqualTo(100m));
      Assert.That(await Count(), Is.EqualTo(3));
   }

   [Test]
   public async Task Stored_completion_is_counted_only_while_the_lesson_is_eligible()
   {
      await Complete(Learner, _courseId, _lessonId);
      await using (var db = new CourseAppDbContext(_options))
      {
         var lesson = await db.Contents.FindAsync(_lessonId);
         lesson!.IsActive = false;
         await db.SaveChangesAsync();
      }
      Assert.That(await Progress(Learner, _courseId), Is.EqualTo(new CourseProgressSummary(0, 1)));
      Assert.That(await Count(), Is.EqualTo(1));
      await using (var db = new CourseAppDbContext(_options))
      {
         var lesson = await db.Contents.FindAsync(_lessonId);
         lesson!.IsActive = true;
         await db.SaveChangesAsync();
      }
      Assert.That(await Progress(Learner, _courseId), Is.EqualTo(new CourseProgressSummary(1, 2)));
      Assert.That(await Complete(Learner, _courseId, _lessonId), Is.False);
   }

   [Test]
   public async Task Invalid_lesson_or_course_is_rejected_without_saving_a_completion()
   {
      foreach (var id in new[] { 0, -1, int.MaxValue, _hiddenLessonId, _hiddenSectionLessonId, _foreignLessonId })
         Assert.ThrowsAsync<ArgumentException>(async () => await Complete(Learner, _courseId, id));
      Assert.ThrowsAsync<ArgumentException>(async () => await Complete(Learner, Guid.Empty, _lessonId));
      Assert.ThrowsAsync<ArgumentException>(async () => await Complete(Learner, Guid.NewGuid(), _lessonId));
      Assert.ThrowsAsync<ArgumentException>(async () => await Complete("learner ", _courseId, _lessonId));
      Assert.ThrowsAsync<InvalidOperationException>(async () => await Complete(Learner, _draftId, _draftLessonId));
      Assert.ThrowsAsync<InvalidOperationException>(async () => await Complete(Learner, _inactiveCourseId, _inactiveCourseLessonId));
      Assert.That(await Count(), Is.Zero);
   }

   [Test]
   public async Task The_database_enforces_the_learner_lesson_key()
   {
      await Complete(Learner, _courseId, _lessonId);
      await using var db = new CourseAppDbContext(_options);
      db.Set<LearnerLessonCompletion>().Add(new LearnerLessonCompletion(Learner, _lessonId));
      Assert.ThrowsAsync<DbUpdateException>(async () => await db.SaveChangesAsync());
      Assert.That(await Count(), Is.EqualTo(1));
   }

   [Test]
   public async Task Two_independent_writers_complete_the_same_lesson_once()
   {
      var gate = new TwoWriters();
      var options = new DbContextOptionsBuilder<CourseAppDbContext>(_options).AddInterceptors(gate).Options;
      using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
      var first = Task.Run(() => Complete(Learner, _courseId, _lessonId, options, timeout.Token));
      var second = Task.Run(() => Complete(Learner, _courseId, _lessonId, options, timeout.Token));
      var results = await Task.WhenAll(first, second);
      Assert.That(gate.Contexts.Count, Is.EqualTo(2));
      Assert.That(gate.Contexts.Values.Distinct().Count(), Is.EqualTo(2));
      Assert.That(results, Is.EquivalentTo(new[] { true, false }));
      Assert.That(await Count(), Is.EqualTo(1));
      Assert.That(await Progress(Learner, _courseId), Is.EqualTo(new CourseProgressSummary(1, 2)));
   }

   [Test]
   public async Task A_failed_insert_without_a_saved_completion_remains_a_failure()
   {
      await using (var db = new CourseAppDbContext(_options))
      {
         await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER fail_completion BEFORE INSERT ON LearnerLessonCompletions
            BEGIN SELECT RAISE(ABORT, 'Synthetic database failure'); END;
            """);
      }
      Assert.ThrowsAsync<DbUpdateException>(async () => await Complete(Learner, _courseId, _lessonId));
      Assert.That(await Count(), Is.Zero);
   }

   private async Task<bool> Complete(string learner, Guid courseId, int lessonId,
      DbContextOptions<CourseAppDbContext>? options = null, CancellationToken cancellationToken = default)
   {
      await using var db = new CourseAppDbContext(options ?? _options);
      return await new LearnerCourseProgressRepository(db).CompleteLessonAsync(learner, courseId, lessonId, cancellationToken);
   }

   private async Task<CourseProgressSummary> Progress(string learner, Guid courseId)
   {
      await using var db = new CourseAppDbContext(_options);
      return await new LearnerCourseProgressRepository(db).GetProgressAsync(learner, courseId);
   }

   private async Task<int> Count()
   {
      await using var db = new CourseAppDbContext(_options);
      return await db.Set<LearnerLessonCompletion>().CountAsync();
   }

   private static CourseDefinition Course(Guid categoryId, bool draft = false)
   {
      var details = new CourseDraftDetails("Course", "Summary", "Description", 0,
         new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
         categoryId, SkillLevel.BEGINNER);
      return draft ? CourseDefinition.CreateDraft(details, "synthetic-instructor") :
         new CourseDefinition(Guid.NewGuid(), details.Name, details.ShortDescription, details.Description,
            details.FullPrice, details.MainImage, details.IntroVideo, categoryId, "synthetic-instructor", details.Level);
   }

   private static CourseContent AddLesson(CourseDefinition course)
   {
      var section = new CourseSection("Lessons");
      var lesson = Document();
      section.AddContent(lesson);
      course.AddSection(section);
      return lesson;
   }

   private static CourseDocumentContent Document() => new(0, "Document", new Blob("https://example.invalid/lesson.pdf"));

   private sealed class TwoWriters : SaveChangesInterceptor
   {
      private readonly TaskCompletionSource _bothReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
      public ConcurrentDictionary<Guid, DbConnection> Contexts { get; } = new();

      public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
         InterceptionResult<int> result, CancellationToken cancellationToken = default)
      {
         var context = eventData.Context!;
         if (context.ChangeTracker.Entries<LearnerLessonCompletion>().Any(entry => entry.State == EntityState.Added))
         {
            Contexts.TryAdd(context.ContextId.InstanceId, context.Database.GetDbConnection());
            if (Contexts.Count == 2)
               _bothReady.TrySetResult();
            await _bothReady.Task.WaitAsync(cancellationToken);
         }
         return result;
      }
   }
}
