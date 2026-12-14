using Edu_Infinite.Course.Core.Aggregates.Course;
using FluentValidation;

namespace Edu_Infinite.Course.Core.Aggregates.Course.Validators
{
   internal class CourseDefinitionValidator : AbstractValidator<CourseDefinition>
   {
      public CourseDefinitionValidator()
      {
         RuleFor(i => i.Id).NotNull();
         RuleFor(i => i.Name).NotEmpty().MaximumLength(200);
         RuleFor(i => i.ShortDescription).NotEmpty().MaximumLength(500);
         RuleFor(i => i.Description).NotEmpty();
         RuleFor(i => i.IntroVideo).NotNull();
         RuleFor(i => i.FullPrice).Must(v => v >= 0);
         RuleFor(i => i.Level).NotNull();
         RuleFor(i => i.MainImage).NotNull();
      }
      public void ValidateForPublication(CourseDefinition definition)
      {
         this.ValidateAndThrow(definition);

         var validator = new InlineValidator<CourseDefinition>();
         validator.RuleFor(i => i.Sections).Must(sections => sections.Any(section =>
            !string.IsNullOrWhiteSpace(section.Name) && section.Name.Length <= 200 &&
            (section.Contents.Any(content => !string.IsNullOrWhiteSpace(content.Title) && content.Content is not null)
             || section.Quizzes.Count > 0 || section.Assignments.Count > 0)))
            .WithMessage("Add at least one section with valid content before publishing.");
         validator.ValidateAndThrow(definition);
      }

      public void ValidateNewSection(CourseDefinition definition, CourseSection section)
      {
         ValidateSectionName(definition, section.Name);
      }

      public void ValidateSectionName(CourseDefinition definition, string sectionName, CourseSection? existing = null)
      {
         var validator = new InlineValidator<CourseDefinition>();
         validator.RuleFor(i => i.Sections).Must(i => !i.Any(s => s != existing && s.Name == sectionName));
         validator.ValidateAndThrow(definition);
      }
   }
}
