using Edu_Infinit.Course.Core.Aggregates.Category;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Aggregates.Course.Events;
using Edu_Infinite.Course.Core.Specs;
using Edu_Infinite.Course.Infrastructure.Database;
using Edu_Infinite.Course.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Course.Infrastructure.Tests
{
   public class CourseDetailsTests
   {
      [Test]
      public async Task Details_read_registered_sections_and_their_document_from_a_fresh_context()
      {
         await using var connection = new SqliteConnection("Data Source=:memory:");
         await connection.OpenAsync();
         var options = new DbContextOptionsBuilder<CourseAppDbContext>().UseSqlite(connection).Options;
         var category = new CourseCategory(Guid.NewGuid(), "Sample category", null);
         var course = new CourseDefinition(Guid.NewGuid(), "Sample course", "Summary", "Description", 0,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            category.Id, "synthetic-instructor", SkillLevel.BEGINNER);

         await using (var context = new CourseAppDbContext(options))
         {
            await context.Database.EnsureCreatedAsync();
            context.Categories.Add(category);
            context.Courses.Add(course);
            await context.SaveChangesAsync();
         }

         CourseDefinition definition;
         await using (var context = new CourseAppDbContext(options))
            definition = (await new CourseRepository(context).GetByIdAsync(course.Id))!;

         definition.AddSection(new CourseSection("Z Introduction"));
         definition.AddSection(new CourseSection("A Exercises"));
         foreach (var request in definition.Events.OfType<NewCourseSectionAddedEvent>())
         {
            await using var context = new CourseAppDbContext(options);
            await new CourseRepository(context).AddSection(request.Section);
         }

         CourseSection section;
         await using (var context = new CourseAppDbContext(options))
         {
            var details = (await new CourseRepository(context)
               .SingleOrDefaultAsync(new GetFullCourseInfoSpec(course.Id.ToString())))!;
            section = details.Sections.Single(i => i.Name == "A Exercises");
         }

         section.AddContent(new CourseDocumentContent(0, "Exercise notes", new Blob("https://example.invalid/notes.pdf")));
         await using (var context = new CourseAppDbContext(options))
            await new CourseRepository(context).AddContent(section.Events.OfType<ContentAddedEvent>().Single().Content);

         await using (var context = new CourseAppDbContext(options))
         {
            var repository = new CourseRepository(context);
            var details = await repository.SingleOrDefaultAsync(new GetFullCourseInfoSpec(course.Id.ToString()));
            Assert.That(details, Is.Not.Null);
            var sections = details!.Sections.ToArray();
            Assert.That(sections.Select(i => i.Name), Is.EqualTo(new[] { "Z Introduction", "A Exercises" }));
            Assert.That(sections[0].Contents, Is.Empty);
            Assert.That(sections[1].Contents.Single().Title, Is.EqualTo("Exercise notes"));
         }
      }
   }
}
