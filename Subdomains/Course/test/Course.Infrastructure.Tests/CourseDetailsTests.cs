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
      public async Task Details_read_course_metadata_and_section_media_from_a_fresh_context()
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
         {
            await new CourseRepository(context).AddContent(section.Events.OfType<ContentAddedEvent>().Single().Content);
            // Seed a persisted video without opening a file or invoking MediaInfo.
            await context.Database.ExecuteSqlInterpolatedAsync($"""
               INSERT INTO Contents (Content, CreatedDateTime, Discriminator, IsActive, IsDelete, SectionId, Size, Title)
               VALUES ({"https://example.invalid/lesson.mp4"}, {DateTime.UnixEpoch}, {"CourseVideoContent"}, {true}, {false}, {section.Id}, {42f}, {"Lesson video"})
               """);
         }

         await using (var context = new CourseAppDbContext(options))
         {
            var repository = new CourseRepository(context);
            var details = await repository.SingleOrDefaultAsync(new GetFullCourseInfoSpec(course.Id.ToString()));
            Assert.That(details, Is.Not.Null);
            Assert.That(details!.Description, Is.EqualTo("Description"));
            Assert.That(details.MainImage.ToString(), Is.EqualTo("https://example.invalid/cover.png"));
            Assert.That(details.IntroVideo.ToString(), Is.EqualTo("https://example.invalid/intro.mp4"));
            var sections = details.Sections.ToArray();
            Assert.That(sections.Select(i => i.Name), Is.EqualTo(new[] { "Z Introduction", "A Exercises" }));
            Assert.That(sections[0].Contents, Is.Empty);
            Assert.That(sections[1].Contents.OfType<CourseDocumentContent>().Single().Title, Is.EqualTo("Exercise notes"));
            var video = sections[1].Contents.OfType<CourseVideoContent>().Single();
            Assert.That(video.Title, Is.EqualTo("Lesson video"));
            Assert.That(video.Size, Is.EqualTo(42f));
         }
      }
   }
}
