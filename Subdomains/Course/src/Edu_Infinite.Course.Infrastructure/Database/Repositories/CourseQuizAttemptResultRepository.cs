using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Edu_Infinite.Course.Infrastructure.Database.Repositories
{
   internal class CourseQuizAttemptResultRepository : ICourseQuizAttemptResultRepository
   {
      private readonly CourseAppDbContext dbContext;

      public CourseQuizAttemptResultRepository(CourseAppDbContext dbContext)
      {
         this.dbContext = dbContext;
      }

      public async Task<CourseQuizAttemptSaveOutcome> SaveAsync(CourseQuizAttemptResult result, CancellationToken cancellationToken = default)
      {
         ArgumentNullException.ThrowIfNull(result);

         if (!await QuizExists(result.QuizId, cancellationToken))
            return new(CourseQuizAttemptSaveStatus.QuizNotFound, null);

         // Insert first and let the primary key decide; no read-then-write window for concurrent saves.
         var entry = dbContext.QuizAttemptResults.Add(result);
         try
         {
            await dbContext.SaveChangesAsync(cancellationToken);
            return new(CourseQuizAttemptSaveStatus.Created, result);
         }
         catch (DbUpdateException)
         {
            entry.State = EntityState.Detached;

            var existing = await dbContext.QuizAttemptResults.AsNoTracking()
               .SingleOrDefaultAsync(i => i.AttemptId == result.AttemptId, cancellationToken);
            if (existing is not null)
               return existing.IsSameOutcomeAs(result)
                  ? new(CourseQuizAttemptSaveStatus.AlreadyRecorded, existing)
                  : new(CourseQuizAttemptSaveStatus.Conflict, null);

            if (!await QuizExists(result.QuizId, cancellationToken))
               return new(CourseQuizAttemptSaveStatus.QuizNotFound, null);

            throw;
         }
      }

      public Task<CourseQuizAttemptResult?> GetAsync(Guid attemptId, string learnerSubject, CancellationToken cancellationToken = default)
      {
         return dbContext.QuizAttemptResults.AsNoTracking()
            .SingleOrDefaultAsync(i => i.AttemptId == attemptId && i.LearnerSubject == learnerSubject, cancellationToken);
      }

      private Task<bool> QuizExists(int quizId, CancellationToken cancellationToken) =>
         dbContext.Set<CourseQuiz>().AnyAsync(i => i.Id == quizId, cancellationToken);
   }
}
