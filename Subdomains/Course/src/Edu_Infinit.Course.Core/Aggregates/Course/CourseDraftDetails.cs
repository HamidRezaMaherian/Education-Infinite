using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.SharedKernel.ValueObjects;

namespace Edu_Infinite.Course.Core.Aggregates.Course
{
   public record CourseDraftDetails(string Name, string ShortDescription, string Description, decimal FullPrice,
      Blob MainImage, Blob IntroVideo, Guid CategoryId, SkillLevel Level);

   public record CourseDraftSectionEdit(int? SectionId, string Name, CourseContent? Media = null,
      CourseQuiz? Quiz = null, CourseAssignment? Assignment = null);
}
