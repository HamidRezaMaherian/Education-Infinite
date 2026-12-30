using System.Text.Json;
using Edu_Infinit.Course.Core.Aggregates.Category;
using Edu_Infinite.Api.Shared.Specifications;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Infrastructure.Database;
using Edu_Infinite.Course.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Course.Infrastructure.Tests
{
   public class PublicCourseOutlineTests
   {
      [Test]
      public async Task Outline_requires_publication_and_activation_and_returns_only_lesson_titles()
      {
         await using var connection = new SqliteConnection("Data Source=:memory:");
         await connection.OpenAsync();
         var options = new DbContextOptionsBuilder<CourseAppDbContext>().UseSqlite(connection).Options;
         await using var db = new CourseAppDbContext(options);
         await db.Database.EnsureCreatedAsync();
         var category = new CourseCategory(Guid.NewGuid(), "Languages", null);
         var details = new CourseDraftDetails("Spanish", "Summary", "Description", 0,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            category.Id, SkillLevel.BEGINNER);
         var course = CourseDefinition.CreateDraft(details, "synthetic-instructor");
         course.EditDraft(null, new CourseDraftSectionEdit(null, "Greetings",
            new CourseDocumentContent(0, "Vocabulary", new Blob("https://example.invalid/private.pdf")),
            new CourseQuiz("Quiz", new[] { new CourseQuizQuestion("Private question?", new[] { "Yes", "No" }, 0) }),
            new CourseAssignment("Task", "Private instructions")));
         db.Categories.Add(category);
         db.Courses.Add(course);
         await db.SaveChangesAsync();

         var repository = new CourseRepository(db);
         var spec = new PublicCourseOutlineSpec(course.Id);
         Assert.That(await repository.SingleOrDefaultAsync(spec), Is.Null);
         course.Publish();
         course.IsActive = false;
         await db.SaveChangesAsync();
         Assert.That(await repository.SingleOrDefaultAsync(spec), Is.Null);

         course.IsActive = true;
         await db.SaveChangesAsync();
         db.ChangeTracker.Clear();
         var outline = await repository.SingleOrDefaultAsync(spec);
         Assert.That(outline, Is.Not.Null);
         Assert.That(outline!.Definition.Name, Is.EqualTo("Spanish"));
         Assert.That(outline.Definition.MainImage, Is.EqualTo(details.MainImage.ToString()));
         Assert.That(outline.Definition.IntroVideo, Is.EqualTo(details.IntroVideo.ToString()));
         var json = JsonSerializer.SerializeToElement(outline);
         Assert.That(json.EnumerateObject().Select(i => i.Name), Is.EquivalentTo(new[] { "Definition", "Sections" }));
         var section = json.GetProperty("Sections")[0];
         Assert.That(section.EnumerateObject().Select(i => i.Name), Is.EquivalentTo(new[] { "Name", "Contents" }));
         Assert.That(section.GetProperty("Name").GetString(), Is.EqualTo("Greetings"));
         var lesson = section.GetProperty("Contents")[0];
         Assert.That(lesson.EnumerateObject().Select(i => i.Name), Is.EqualTo(new[] { "Title" }));
         Assert.That(lesson.GetProperty("Title").GetString(), Is.EqualTo("Vocabulary"));
      }
   }
}
