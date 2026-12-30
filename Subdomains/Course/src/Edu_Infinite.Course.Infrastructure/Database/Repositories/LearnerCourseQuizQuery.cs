using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Edu_Infinite.Course.Infrastructure.Database.Repositories
{
   internal sealed class LearnerCourseQuizQuery : ILearnerCourseQuizQuery
   {
      private readonly CourseAppDbContext dbContext;

      public LearnerCourseQuizQuery(CourseAppDbContext dbContext)
      {
         ArgumentNullException.ThrowIfNull(dbContext);
         this.dbContext = dbContext;
      }

      public async Task<LearnerCourseQuiz?> GetAsync(
         Guid courseId,
         int sectionId,
         int quizId,
         CancellationToken cancellationToken = default)
      {
         cancellationToken.ThrowIfCancellationRequested();

         if (courseId == Guid.Empty || sectionId <= 0 || quizId <= 0)
            return null;

         var projected = await (
            from quiz in dbContext.Set<CourseQuiz>().AsNoTracking()
            join section in dbContext.Sections.AsNoTracking() on quiz.SectionId equals section.Id
            join course in dbContext.Courses.AsNoTracking() on section.DefinitionId equals course.Id
            where quiz.Id == quizId
               && section.Id == sectionId
               && course.Id == courseId
               && !course.IsDraft
               && course.IsActive
               && !EF.Property<bool>(course, "IsDelete")
               && section.IsActive
               && !EF.Property<bool>(section, "IsDelete")
               && quiz.IsActive
               && !EF.Property<bool>(quiz, "IsDelete")
            select new ProjectedQuiz
            {
               Id = quiz.Id,
               Title = quiz.Title,
               Questions = quiz.Questions
            }).SingleOrDefaultAsync(cancellationToken);

         if (projected is null)
            return null;

         var questions = new LearnerCourseQuizQuestion[projected.Questions.Count];
         for (var i = 0; i < projected.Questions.Count; i++)
         {
            var question = projected.Questions[i];
            questions[i] = new LearnerCourseQuizQuestion(question.Prompt, question.Options);
         }

         return new LearnerCourseQuiz(projected.Id, projected.Title, questions);
      }

      private sealed class ProjectedQuiz
      {
         public int Id { get; init; }
         public string Title { get; init; } = null!;
         public IReadOnlyList<CourseQuizQuestion> Questions { get; init; } = Array.Empty<CourseQuizQuestion>();
      }
   }
}
