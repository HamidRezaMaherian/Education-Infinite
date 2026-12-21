using Edu_Infinite.Course.Application;

namespace Edu_Infinite.Course.Infrastructure.Database;

internal sealed class LearnerCourseAccess(CourseAppDbContext db) : ILearnerCourseAccess
{
   public Task<bool> HasLearnerAccessAsync(string? learnerId, Guid courseId, CancellationToken cancellationToken = default) =>
      db.HasLearnerAccessAsync(learnerId, courseId, cancellationToken);
}
