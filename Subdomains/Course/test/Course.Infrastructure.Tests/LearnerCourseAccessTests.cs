using Edu_Infinit.Course.Core.Aggregates.Category;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Course.Infrastructure.Tests;

public class LearnerCourseAccessTests
{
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
      var sql = db.GetService<IMigrator>().GenerateScript("20261213165011_CourseDraftStatus",
         "20261213170000_LearnerCourseGrants");
      TestContext.Out.WriteLine(sql);
      Assert.That(sql, Does.Contain("CREATE TABLE [LearnerCourseGrants]"));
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
