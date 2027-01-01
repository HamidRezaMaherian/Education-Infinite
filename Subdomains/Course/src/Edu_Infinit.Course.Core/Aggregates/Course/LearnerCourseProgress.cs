namespace Edu_Infinite.Course.Core.Aggregates.Course
{
   public class LearnerCourseProgress
   {
      private readonly HashSet<int> _completedLessonIds;

      // The calling use case must resolve the authenticated learner and verify course access.
      public LearnerCourseProgress(string learnerId, Guid courseId)
         : this(learnerId, courseId, Array.Empty<int>())
      {
      }

      public LearnerCourseProgress(string learnerId, Guid courseId, IEnumerable<int> completedLessonIds)
      {
         // Match the validated Identity subject and learner course access contract.
         if (string.IsNullOrWhiteSpace(learnerId) || learnerId.Length > 450 || learnerId.EndsWith(' '))
            throw new ArgumentException("A valid Identity subject is required.", nameof(learnerId));
         if (courseId == Guid.Empty)
            throw new ArgumentException("A course ID is required.", nameof(courseId));

         ArgumentNullException.ThrowIfNull(completedLessonIds);
         _completedLessonIds = completedLessonIds.ToHashSet();
         if (_completedLessonIds.Any(id => id <= 0))
            throw new ArgumentException("Completed lessons must have valid IDs.", nameof(completedLessonIds));

         LearnerId = learnerId;
         CourseId = courseId;
      }

      public string LearnerId { get; }
      public Guid CourseId { get; }

      public bool CompleteLesson(CourseDefinition course, int lessonId)
      {
         if (!GetEligibleLessonIds(course).Contains(lessonId))
            throw new ArgumentException("The lesson is not available in this course.", nameof(lessonId));

         return _completedLessonIds.Add(lessonId);
      }

      public CourseProgressSummary GetProgress(CourseDefinition course)
      {
         var lessonIds = GetEligibleLessonIds(course);
         return new CourseProgressSummary(lessonIds.Count(_completedLessonIds.Contains), lessonIds.Count);
      }

      private HashSet<int> GetEligibleLessonIds(CourseDefinition course)
      {
         ArgumentNullException.ThrowIfNull(course);
         if (course.Id != CourseId)
            throw new ArgumentException("The course does not match this progress.", nameof(course));
         if (course.IsDraft || !course.IsActive)
            throw new InvalidOperationException("Progress requires an active published course.");

         return course.Sections.Where(section => section.IsActive)
            .SelectMany(section => section.Contents)
            .Where(content => content.IsActive && content.Id > 0)
            .Select(content => content.Id)
            .ToHashSet();
      }
   }

   public record CourseProgressSummary(int CompletedLessons, int EligibleLessons)
   {
      public decimal? Percentage => EligibleLessons == 0 ? null : CompletedLessons * 100m / EligibleLessons;
   }
}
