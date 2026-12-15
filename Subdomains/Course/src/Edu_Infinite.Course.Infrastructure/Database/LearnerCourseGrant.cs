namespace Edu_Infinite.Course.Infrastructure.Database;

internal sealed class LearnerCourseGrant
{
   public const int MaxLearnerIdLength = 450;

   public string LearnerId { get; private set; }
   public Guid CourseId { get; private set; }

   public LearnerCourseGrant(string learnerId, Guid courseId)
   {
      if (!IsValidLearnerId(learnerId))
         throw new ArgumentException("A valid Identity subject is required.", nameof(learnerId));
      if (courseId == Guid.Empty)
         throw new ArgumentException("A course ID is required.", nameof(courseId));

      LearnerId = learnerId;
      CourseId = courseId;
   }

   // SQL Server pads string comparisons with spaces, including under binary collations.
   internal static bool IsValidLearnerId(string? id) =>
      !string.IsNullOrWhiteSpace(id) && id.Length <= MaxLearnerIdLength && !id.EndsWith(' ');
}
