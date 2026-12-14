using Ardalis.Specification;
using Edu_Infinite.Course.Core.Aggregates.Course;

namespace Edu_Infinite.Course.Core.Specs
{
   public class GetCourseDraftSpec : SingleResultSpecification<CourseDefinition>
   {
      public GetCourseDraftSpec(Guid courseId)
      {
         Query.Where(i => i.Id == courseId && i.IsDraft)
            .Include(i => i.Sections).ThenInclude(i => i.Contents)
            .Include(i => i.Sections).ThenInclude(i => i.Quizzes)
            .Include(i => i.Sections).ThenInclude(i => i.Assignments);
      }
   }
}
