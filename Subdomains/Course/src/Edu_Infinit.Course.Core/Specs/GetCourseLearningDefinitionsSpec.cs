using Ardalis.Specification;
using Edu_Infinite.Course.Core.Aggregates.Course;

namespace Edu_Infinite.Course.Core.Specs
{
   public class GetCourseLearningDefinitionsSpec : SingleResultSpecification<CourseDefinition>
   {
      public GetCourseLearningDefinitionsSpec(Guid courseId)
      {
         Query.Where(i => i.Id == courseId)
            .Include(i => i.Sections).ThenInclude(i => i.Quizzes)
            .Include(i => i.Sections).ThenInclude(i => i.Assignments);
      }
   }
}
