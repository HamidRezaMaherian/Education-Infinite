namespace Edu_Infinite.Course.Application;

public interface ILearnerCourseAccess
{
   Task<bool> HasLearnerAccessAsync(string? learnerId, Guid courseId, CancellationToken cancellationToken = default);
}
