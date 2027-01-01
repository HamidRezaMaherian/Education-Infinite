using Edu_Infinit.Course.Core.Aggregates.Category;
using Edu_Infinite.Course.Application;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Infrastructure;
using Edu_Infinite.Course.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Course.Infrastructure.Tests;

public class LearnerCourseAccessTests
{
   [Test]
   public async Task Registered_application_contract_requires_an_explicit_grant_for_the_exact_pair()
   {
      await using var connection = new SqliteConnection("Data Source=:memory:");
      await connection.OpenAsync();
      var options = new DbContextOptionsBuilder<CourseAppDbContext>().UseSqlite(connection).Options;
      var services = new ServiceCollection();
      services.RegisterCourseApp();
      services.Replace(ServiceDescriptor.Scoped<DbContextOptions<CourseAppDbContext>>(_ => options));
      await using var provider = services.BuildServiceProvider(validateScopes: true);

      var category = new CourseCategory(Guid.NewGuid(), "Category", null);
      var courseId = Guid.NewGuid();
      var otherCourseId = Guid.NewGuid();
      const string learner = "Synthetic-Learner";

      await using (var setup = provider.CreateAsyncScope())
      {
         var db = setup.ServiceProvider.GetRequiredService<CourseAppDbContext>();
         await db.Database.EnsureCreatedAsync();
         db.Categories.Add(category);
         db.Courses.AddRange(
            new CourseDefinition(courseId, "Course", "Summary", "Description", 0,
               new("https://example.invalid/cover"), new("https://example.invalid/intro"),
               category.Id, "synthetic-instructor", SkillLevel.BEGINNER),
            new CourseDefinition(otherCourseId, "Other course", "Summary", "Description", 0,
               new("https://example.invalid/cover"), new("https://example.invalid/intro"),
               category.Id, "synthetic-instructor", SkillLevel.BEGINNER));
         await db.SaveChangesAsync();

         var access = setup.ServiceProvider.GetRequiredService<ILearnerCourseAccess>();
         Assert.That(await access.HasLearnerAccessAsync(learner, courseId), Is.False);
         db.LearnerCourseGrants.Add(new LearnerCourseGrant(learner, courseId));
         await db.SaveChangesAsync();
      }

      await using var scope = provider.CreateAsyncScope();
      var reader = scope.ServiceProvider.GetRequiredService<ILearnerCourseAccess>();
      Assert.That(await reader.HasLearnerAccessAsync(learner, courseId), Is.True);
      Assert.That(await reader.HasLearnerAccessAsync("synthetic-learner", courseId), Is.False);
      Assert.That(await reader.HasLearnerAccessAsync(learner, otherCourseId), Is.False);
   }

   [Test]
   public async Task Explicit_grant_persists_for_only_the_exact_learner_and_course()
   {
      await using var connection = new SqliteConnection("Data Source=:memory:");
      await connection.OpenAsync();
      var options = new DbContextOptionsBuilder<CourseAppDbContext>().UseSqlite(connection).Options;
      var courseId = Guid.NewGuid();
      const string learner = "Synthetic-Learner";

      await using (var db = new CourseAppDbContext(options))
      {
         await db.Database.EnsureCreatedAsync();
         var category = new CourseCategory(Guid.NewGuid(), "Category", null);
         db.Categories.Add(category);
         db.Courses.Add(new CourseDefinition(courseId, "Course", "Summary", "Description", 0,
            new("https://example.invalid/cover"), new("https://example.invalid/intro"),
            category.Id, "instructor", SkillLevel.BEGINNER));
         await db.SaveChangesAsync();

         Assert.That(await db.HasLearnerAccessAsync(learner, courseId), Is.False);
         db.LearnerCourseGrants.Add(new LearnerCourseGrant(learner, courseId));
         await db.SaveChangesAsync();
      }

      await using var reader = new CourseAppDbContext(options);
      Assert.That(await reader.HasLearnerAccessAsync(learner, courseId), Is.True);
      Assert.That(await reader.HasLearnerAccessAsync("synthetic-learner", courseId), Is.False);
      Assert.That(await reader.HasLearnerAccessAsync(null, courseId), Is.False);
      Assert.That(await reader.HasLearnerAccessAsync(learner, Guid.NewGuid()), Is.False);
      reader.LearnerCourseGrants.Add(new LearnerCourseGrant(learner, courseId));
      Assert.ThrowsAsync<DbUpdateException>(async () => await reader.SaveChangesAsync());
   }

   [Test]
   public void Migration_generates_the_grant_table_offline()
   {
      var options = new DbContextOptionsBuilder<CourseAppDbContext>().UseSqlServer().Options;
      using var db = new CourseAppDbContext(options);
      var sql = db.GetService<IMigrator>().GenerateScript("20261226204013_CourseQuizAttemptResults",
         "20261229192356_LearnerCourseGrants");
      TestContext.Out.WriteLine(sql);
      Assert.That(sql, Does.Contain("CREATE TABLE [LearnerCourseGrants]"));
      Assert.That(sql, Does.Not.Contain("QuizAttemptResults"));
      Assert.That(db.Database.HasPendingModelChanges(), Is.False);
   }

   [TestCase(null)]
   [TestCase("")]
   [TestCase(" ")]
   [TestCase("learner ")]
   public void Grant_requires_a_learner(string? learner)
   {
      Assert.That(() => new LearnerCourseGrant(learner!, Guid.NewGuid()), Throws.ArgumentException);
   }
}
