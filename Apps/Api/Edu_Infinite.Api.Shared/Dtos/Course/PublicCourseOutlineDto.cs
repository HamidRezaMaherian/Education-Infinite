namespace Edu_Infinite.Api.Shared.Dtos.Course
{
   public record PublicCourseOutlineDto(CourseDefinitionDto Definition, List<PublicCourseSectionDto> Sections);
   public record PublicCourseSectionDto(string Name, List<PublicCourseLessonDto> Contents);
   public record PublicCourseLessonDto(string Title);
}
