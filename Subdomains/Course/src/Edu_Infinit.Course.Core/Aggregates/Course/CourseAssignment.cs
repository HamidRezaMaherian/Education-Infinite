using Edu_Infinite.SharedKernel;

namespace Edu_Infinite.Course.Core.Aggregates.Course
{
   public class CourseAssignment : BaseEntity<int>
   {
      public CourseAssignment(string title, string instructions)
      {
         ArgumentException.ThrowIfNullOrWhiteSpace(title);
         ArgumentException.ThrowIfNullOrWhiteSpace(instructions);

         Title = title;
         Instructions = instructions;
      }

      public int SectionId { get; internal set; }
      public string Title { get; private set; }
      public string Instructions { get; private set; }
   }
}
