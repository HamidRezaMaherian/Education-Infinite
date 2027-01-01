using Edu_Infinite.Course.Core.Aggregates.Course;
using Microsoft.EntityFrameworkCore;

namespace Edu_Infinite.Course.Infrastructure.Database.Repositories;

// The application must check the learner's course grant before calling this repository.
internal sealed class LearnerCourseProgressRepository(CourseAppDbContext db)
{
   public async Task<bool> CompleteLessonAsync(string learnerId, Guid courseId, int lessonId,
      CancellationToken cancellationToken = default)
   {
      var progress = new LearnerCourseProgress(learnerId, courseId);
      var course = await LoadCourse(courseId, cancellationToken);
      progress.CompleteLesson(course, lessonId);

      var completions = db.Set<LearnerLessonCompletion>();
      var existing = completions.Where(i => i.LearnerId == learnerId && i.LessonId == lessonId);
      if (await existing.AnyAsync(cancellationToken))
         return false;

      var completion = new LearnerLessonCompletion(learnerId, lessonId);
      completions.Add(completion);
      try
      {
         await db.SaveChangesAsync(cancellationToken);
         return true;
      }
      catch (DbUpdateException error) when (error.Entries.Count == 1 && ReferenceEquals(error.Entries[0].Entity, completion))
      {
         // A competing request may have inserted the same completion after the lookup.
         db.Entry(completion).State = EntityState.Detached;
         if (await existing.AnyAsync(cancellationToken))
            return false;
         throw;
      }
   }

   public async Task<CourseProgressSummary> GetProgressAsync(string learnerId, Guid courseId,
      CancellationToken cancellationToken = default)
   {
      var course = await LoadCourse(courseId, cancellationToken);
      var completedIds = await (from completion in db.Set<LearnerLessonCompletion>()
         join content in db.Contents on completion.LessonId equals content.Id
         join section in db.Sections on content.SectionId equals section.Id
         where completion.LearnerId == learnerId && section.DefinitionId == courseId
         select completion.LessonId).ToListAsync(cancellationToken);

      return new LearnerCourseProgress(learnerId, courseId, completedIds).GetProgress(course);
   }

   private async Task<CourseDefinition> LoadCourse(Guid courseId, CancellationToken cancellationToken) =>
      await db.Courses.AsNoTracking().Include(course => course.Sections).ThenInclude(section => section.Contents)
         .SingleOrDefaultAsync(course => course.Id == courseId, cancellationToken)
      ?? throw new ArgumentException("The course does not exist.", nameof(courseId));
}
