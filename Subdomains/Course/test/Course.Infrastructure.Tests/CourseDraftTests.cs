using Edu_Infinit.Course.Core.Aggregates.Category;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Interfaces;
using Edu_Infinite.Course.Core.Specs;
using Edu_Infinite.Course.Infrastructure.Commands;
using Edu_Infinite.Course.Infrastructure.Database;
using Edu_Infinite.Course.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel.ValueObjects;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Course.Infrastructure.Tests
{
   public class CourseDraftTests
   {
      [Test]
      public async Task Commands_save_a_hidden_draft_and_edit_its_section_without_replacing_existing_content()
      {
         await using var connection = new SqliteConnection("Data Source=:memory:");
         await connection.OpenAsync();

         var services = new ServiceCollection();
         services.AddDbContext<CourseAppDbContext>(options => options.UseSqlite(connection));
         services.AddMediatR(i => i.RegisterServicesFromAssembly(typeof(CourseDraftCommandHandler).Assembly));
         services.AddScoped<ICourseRepository, CourseRepository>();
         await using var provider = services.BuildServiceProvider();

         var category = new CourseCategory(Guid.NewGuid(), "Sample category", null);
         var published = new CourseDefinition(Guid.NewGuid(), "Existing", "Summary", "Description", 0,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            category.Id, "synthetic-instructor", SkillLevel.BEGINNER)
         {
            IsActive = false
         };
         await using (var scope = provider.CreateAsyncScope())
         {
            var db = scope.ServiceProvider.GetRequiredService<CourseAppDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Categories.Add(category);
            db.Courses.Add(published);
            await db.SaveChangesAsync();
         }

         var details = new CourseDraftDetails("Draft", "Summary", "Description", 0,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            category.Id, SkillLevel.BEGINNER);
         var draftId = await Send(provider, new CreateCourseDraft(details, "synthetic-instructor"));
         Assert.ThrowsAsync<FluentValidation.ValidationException>(async () =>
            await Send(provider, new PublishCourseDraft(draftId)));
         Assert.That(await Send(provider, new EditCourseDraft(published.Id, details)), Is.False);
         Assert.That(await Send(provider, new EditCourseDraft(Guid.NewGuid(), details)), Is.False);

         var firstSection = new CourseDraftSectionEdit(null, "Practice",
            new CourseDocumentContent(0, "Notes", new Blob("https://example.invalid/notes.pdf")),
            new CourseQuiz("Quiz", new[] { new CourseQuizQuestion("Question?", new[] { "Yes", "No" }, 0) }),
            new CourseAssignment("Task", "Explain your reasoning."));
         Assert.That(await Send(provider, new EditCourseDraft(draftId, Section: firstSection)), Is.True);

         int sectionId;
         int videoId;
         int documentId;
         int quizId;
         int assignmentId;
         await using (var scope = provider.CreateAsyncScope())
         {
            var repository = new CourseRepository(scope.ServiceProvider.GetRequiredService<CourseAppDbContext>());
            var draft = (await repository.SingleOrDefaultAsync(new GetCourseDraftSpec(draftId)))!;
            var section = draft.Sections.Single();
            sectionId = section.Id;
            documentId = section.Contents.Single().Id;
            quizId = section.Quizzes.Single().Id;
            assignmentId = section.Assignments.Single().Id;
         }

         var badEdit = new CourseDraftSectionEdit(sectionId, "Invalid",
            new CourseDocumentContent(0, "Foreign document", new Blob("https://example.invalid/other.pdf")) { Id = documentId + 1 });
         Assert.ThrowsAsync<ArgumentException>(async () =>
            await Send(provider, new EditCourseDraft(draftId, details with { Name = "Invalid" }, badEdit)));

         var video = new CourseVideoContent(0, "Recorded lesson", new Blob("https://example.invalid/lesson.mp4"), 42f);
         Assert.That(await Send(provider, new EditCourseDraft(draftId,
            Section: new CourseDraftSectionEdit(sectionId, "Practice", video))), Is.True);
         await using (var scope = provider.CreateAsyncScope())
         {
            var repository = scope.ServiceProvider.GetRequiredService<ICourseRepository>();
            var draft = (await repository.SingleOrDefaultAsync(new GetCourseDraftSpec(draftId)))!;
            videoId = draft.Sections.Single().Contents.OfType<CourseVideoContent>().Single().Id;
         }

         var updatedSection = new CourseDraftSectionEdit(sectionId, "Practice updated",
            new CourseDocumentContent(0, "Updated notes", new Blob("https://example.invalid/revised.pdf")) { Id = documentId },
            new CourseQuiz("Updated quiz", new[] { new CourseQuizQuestion("A or B?", new[] { "A", "B" }, 1) }) { Id = quizId },
            new CourseAssignment("Updated task", "Compare the options.") { Id = assignmentId });
         Assert.That(await Send(provider, new EditCourseDraft(draftId,
            details with { Name = "Draft updated", Description = "Revised description" }, updatedSection)), Is.True);
         var revisedVideo = new CourseVideoContent(0, "Updated lesson", new Blob("https://example.invalid/lesson-v2.mp4"), 43f)
         {
            Id = videoId
         };
         Assert.That(await Send(provider, new EditCourseDraft(draftId,
            Section: new CourseDraftSectionEdit(sectionId, "Practice updated", revisedVideo))), Is.True);

         await using (var scope = provider.CreateAsyncScope())
         {
            var repository = new CourseRepository(scope.ServiceProvider.GetRequiredService<CourseAppDbContext>());
            var draft = (await repository.SingleOrDefaultAsync(new GetCourseDraftSpec(draftId)))!;
            var section = draft.Sections.Single();
            var catalog = await repository.ListAsync(new CourseListFilterSpec(1, 10));
            var legacyList = await repository.ListAsync(new CourseListFilterSpec(1, 10, filterIsActive: false));
            var publicDetails = await repository.SingleOrDefaultAsync(new GetFullCourseInfoSpec(draftId.ToString()));
            var existingDetails = await repository.SingleOrDefaultAsync(new GetFullCourseInfoSpec(published.Id.ToString()));

            Assert.Multiple(() =>
            {
               Assert.That(draft.IsDraft, Is.True);
               Assert.That(draft.IsActive, Is.True);
               Assert.That(draft.Name, Is.EqualTo("Draft updated"));
               Assert.That(draft.Description, Is.EqualTo("Revised description"));
               Assert.That(section.Id, Is.EqualTo(sectionId));
               Assert.That(section.Name, Is.EqualTo("Practice updated"));
               Assert.That(section.Contents.OfType<CourseDocumentContent>().Single().Id, Is.EqualTo(documentId));
               Assert.That(section.Contents.OfType<CourseDocumentContent>().Single().Title, Is.EqualTo("Updated notes"));
               var savedVideo = section.Contents.OfType<CourseVideoContent>().Single();
               Assert.That(savedVideo.Id, Is.EqualTo(videoId));
               Assert.That(savedVideo.Title, Is.EqualTo("Updated lesson"));
               Assert.That(savedVideo.Size, Is.EqualTo(43f));
               Assert.That(section.Quizzes.Single().Id, Is.EqualTo(quizId));
               Assert.That(section.Quizzes.Single().Questions.Single().CorrectOptionIndex, Is.EqualTo(1));
               Assert.That(section.Assignments.Single().Id, Is.EqualTo(assignmentId));
               Assert.That(section.Assignments.Single().Instructions, Is.EqualTo("Compare the options."));
               Assert.That(catalog, Is.Empty);
               Assert.That(legacyList.Select(i => i.Id), Is.EqualTo(new[] { published.Id }));
               Assert.That(publicDetails, Is.Null);
               Assert.That(existingDetails!.Name, Is.EqualTo("Existing"));
            });
         }

         Assert.That(await Send(provider, new PublishCourseDraft(published.Id)), Is.False);
         Assert.That(await Send(provider, new PublishCourseDraft(draftId)), Is.True);
         Assert.That(await Send(provider, new PublishCourseDraft(draftId)), Is.False);
         Assert.That(await Send(provider, new EditCourseDraft(draftId, details)), Is.False);

         await using (var scope = provider.CreateAsyncScope())
         {
            var repository = new CourseRepository(scope.ServiceProvider.GetRequiredService<CourseAppDbContext>());
            var catalog = await repository.ListAsync(new CourseListFilterSpec(1, 10));
            var result = await repository.SingleOrDefaultAsync(new GetFullCourseInfoSpec(draftId.ToString()));
            Assert.That(catalog.Select(i => i.Id), Is.EqualTo(new[] { draftId }));
            Assert.That(result!.Name, Is.EqualTo("Draft updated"));
            Assert.That(await repository.SingleOrDefaultAsync(new GetCourseDraftSpec(draftId)), Is.Null);
         }
      }

      [Test]
      public async Task Draft_media_reference_only_edits_persist_scheme_and_port_changes()
      {
         await using var connection = new SqliteConnection("Data Source=:memory:");
         await connection.OpenAsync();
         var services = new ServiceCollection();
         services.AddDbContext<CourseAppDbContext>(options => options.UseSqlite(connection));
         services.AddMediatR(i => i.RegisterServicesFromAssembly(typeof(CourseDraftCommandHandler).Assembly));
         services.AddScoped<ICourseRepository, CourseRepository>();
         await using var provider = services.BuildServiceProvider();

         const string originalDocument = "http://example.invalid/media/notes.pdf";
         const string revisedDocument = "https://example.invalid/media/notes.pdf";
         const string originalVideo = "https://example.invalid:8443/media/lesson.mp4";
         const string revisedVideo = "https://example.invalid:9443/media/lesson.mp4";
         var category = new CourseCategory(Guid.NewGuid(), "Sample category", null);
         var details = new CourseDraftDetails("Draft", "Summary", "Description", 0,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            category.Id, SkillLevel.BEGINNER);
         var draft = CourseDefinition.CreateDraft(details, "synthetic-instructor");
         var section = new CourseSection("Practice");
         var document = new CourseDocumentContent(0, "Notes", new Blob(originalDocument));
         var video = new CourseVideoContent(0, "Lesson", new Blob(originalVideo), 42f);
         section.AddContent(document);
         section.AddContent(video);
         draft.AddSection(section);

         await using (var scope = provider.CreateAsyncScope())
         {
            var db = scope.ServiceProvider.GetRequiredService<CourseAppDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Categories.Add(category);
            db.Courses.Add(draft);
            await db.SaveChangesAsync();
         }

         Assert.That(await Send(provider, new EditCourseDraft(draft.Id, Section: new(section.Id, section.Name,
            new CourseDocumentContent(0, document.Title, new Blob(revisedDocument)) { Id = document.Id }))), Is.True);
         Assert.That(await Send(provider, new EditCourseDraft(draft.Id, Section: new(section.Id, section.Name,
            new CourseVideoContent(0, video.Title, new Blob(revisedVideo), video.Size) { Id = video.Id }))), Is.True);

         await using var reader = provider.CreateAsyncScope();
         var repository = reader.ServiceProvider.GetRequiredService<ICourseRepository>();
         var saved = (await repository.SingleOrDefaultAsync(new GetCourseDraftSpec(draft.Id)))!;
         var contents = saved.Sections.Single().Contents;
         Assert.Multiple(() =>
         {
            Assert.That(contents.Single(i => i.Id == document.Id).Content.ToString(), Is.EqualTo(revisedDocument));
            Assert.That(contents.Single(i => i.Id == video.Id).Content.ToString(), Is.EqualTo(revisedVideo));
         });
      }

      private static async Task<T> Send<T>(ServiceProvider provider, IRequest<T> request)
      {
         await using var scope = provider.CreateAsyncScope();
         return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
      }
   }
}
