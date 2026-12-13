using Edu_Infinit.Course.Core.Aggregates.Category;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Specs;
using Edu_Infinite.Course.Infrastructure.Database;
using Edu_Infinite.Course.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Course.Infrastructure.Tests
{
   public class CourseDefinitionsTests
   {
      [Test]
      public async Task Quiz_and_assignment_definitions_round_trip_in_the_target_section_only()
      {
         await using var connection = new SqliteConnection("Data Source=:memory:");
         await connection.OpenAsync();
         var options = new DbContextOptionsBuilder<CourseAppDbContext>().UseSqlite(connection).Options;
         var category = new CourseCategory(Guid.NewGuid(), "Sample category", null);
         var course = new CourseDefinition(Guid.NewGuid(), "Sample course", "Summary", "Description", 0,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            category.Id, "synthetic-instructor", SkillLevel.BEGINNER);
         course.AddSection(new CourseSection("Introduction"));
         course.AddSection(new CourseSection("Practice"));

         await using (var context = new CourseAppDbContext(options))
         {
            await context.Database.EnsureCreatedAsync();
            context.Categories.Add(category);
            context.Courses.Add(course);
            await context.SaveChangesAsync();
         }

         await using (var context = new CourseAppDbContext(options))
         {
            var repository = new CourseRepository(context);
            var definition = (await repository.SingleOrDefaultAsync(new GetCourseLearningDefinitionsSpec(course.Id)))!;
            var practice = definition.Sections.Single(i => i.Name == "Practice");
            practice.AddQuiz(new CourseQuiz("Quiz", new[]
            {
               new CourseQuizQuestion("First question?", new[] { "First", "Second" }, 1),
               new CourseQuizQuestion("Second question?", new[] { "Yes", "No" }, 0)
            }));
            practice.AddAssignment(new CourseAssignment("Assignment", "Explain your reasoning."));
            await context.SaveChangesAsync();
         }

         await using (var context = new CourseAppDbContext(options))
         {
            var repository = new CourseRepository(context);
            var definition = (await repository.SingleOrDefaultAsync(new GetCourseLearningDefinitionsSpec(course.Id)))!;
            var introduction = definition.Sections.Single(i => i.Name == "Introduction");
            var practice = definition.Sections.Single(i => i.Name == "Practice");
            var quiz = practice.Quizzes.Single();
            var assignment = practice.Assignments.Single();

            Assert.Multiple(() =>
            {
               Assert.That(introduction.Quizzes, Is.Empty);
               Assert.That(introduction.Assignments, Is.Empty);
               Assert.That(quiz.SectionId, Is.EqualTo(practice.Id));
               Assert.That(quiz.Title, Is.EqualTo("Quiz"));
               Assert.That(quiz.Questions.Select(i => i.Prompt), Is.EqualTo(new[] { "First question?", "Second question?" }));
               Assert.That(quiz.Questions[0].Options, Is.EqualTo(new[] { "First", "Second" }));
               Assert.That(quiz.Questions.Select(i => i.CorrectOptionIndex), Is.EqualTo(new[] { 1, 0 }));
               Assert.That(assignment.SectionId, Is.EqualTo(practice.Id));
               Assert.That(assignment.Title, Is.EqualTo("Assignment"));
               Assert.That(assignment.Instructions, Is.EqualTo("Explain your reasoning."));
            });
         }

         await using (var context = new CourseAppDbContext(options))
         {
            var repository = new CourseRepository(context);
            var details = (await repository.SingleOrDefaultAsync(new GetFullCourseInfoSpec(course.Id.ToString())))!;
            var practice = details.Sections.Single(i => i.Name == "Practice");
            Assert.That(practice.Quizzes, Is.Empty);
            Assert.That(practice.Assignments, Is.Empty);
         }
      }
   }
}
