using Ardalis.Specification;
using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Course.Core.Aggregates.Course;

namespace Edu_Infinite.Api.Shared.Specifications
{
   public class PublicCourseOutlineSpec : SingleResultSpecification<CourseDefinition, PublicCourseOutlineDto>
   {
      public PublicCourseOutlineSpec(Guid courseId)
      {
         Query.Where(course => course.Id == courseId && course.IsActive && !course.IsDraft);
         Query.Select(course => new PublicCourseOutlineDto(new CourseDefinitionDto
         {
            Id = course.Id.ToString(),
            Name = course.Name,
            ShortDescription = course.ShortDescription,
            Description = course.Description,
            FullPrice = course.FullPrice,
            MainImage = course.MainImage.ToString(),
            IntroVideo = course.IntroVideo.ToString(),
            InstructorUserName = course.InstructorUserName,
            CategoryName = course.Category.Name,
            Level = course.Level
         }, course.Sections.Where(section => section.IsActive).OrderBy(section => section.Id)
            .Select(section => new PublicCourseSectionDto(section.Name, section.Contents
               .Where(content => content.IsActive).OrderBy(content => content.Id)
               .Select(content => new PublicCourseLessonDto(content.Title)).ToList())).ToList()));
      }
   }
}
