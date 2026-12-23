using System.Data.Common;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Core.Interfaces;
using Microsoft.Data.SqlClient;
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

         var tracked = dbContext.ChangeTracker.Entries<CourseQuizAttemptResult>()
            .FirstOrDefault(i => i.Entity.AttemptId == result.AttemptId);
         if (tracked is not null)
         {
            var existing = await FindExistingAttempt(result.AttemptId, cancellationToken);
            if (existing is not null)
               return ResolveExistingOutcome(existing, result);

            if (tracked.State != EntityState.Added)
               tracked.State = EntityState.Detached;
         }

         // Insert first and let the primary key decide; no read-then-write window for concurrent saves.
         var entry = tracked is { State: EntityState.Added } && ReferenceEquals(tracked.Entity, result)
            ? tracked
            : dbContext.QuizAttemptResults.Add(result);
         try
         {
            await dbContext.SaveChangesAsync(cancellationToken);
            return new(CourseQuizAttemptSaveStatus.Created, result);
         }
         catch (DbUpdateException ex)
         {
            entry.State = EntityState.Detached;

            if (IsUniqueConstraintViolation(ex, result))
            {
               var existing = await FindExistingAttempt(result.AttemptId, cancellationToken);
               if (existing is not null)
                  return ResolveExistingOutcome(existing, result);
            }

            if (IsForeignKeyConstraintViolation(ex, result) && !await QuizExists(result.QuizId, cancellationToken))
               return new(CourseQuizAttemptSaveStatus.QuizNotFound, null);

            throw;
         }
         catch
         {
            entry.State = EntityState.Detached;
            throw;
         }
      }

      public async Task<CourseQuizAttemptResult?> GetAsync(Guid attemptId, string learnerSubject, CancellationToken cancellationToken = default)
      {
         if (attemptId == Guid.Empty || string.IsNullOrEmpty(learnerSubject))
            return null;

         // Look up by primary key and verify owner ordinally in memory so database collation cannot weaken ownership.
         var candidate = await FindExistingAttempt(attemptId, cancellationToken);
         return candidate is not null && string.Equals(candidate.LearnerSubject, learnerSubject, StringComparison.Ordinal)
            ? candidate
            : null;
      }

      private Task<CourseQuizAttemptResult?> FindExistingAttempt(Guid attemptId, CancellationToken cancellationToken) =>
         dbContext.QuizAttemptResults.AsNoTracking()
            .SingleOrDefaultAsync(i => i.AttemptId == attemptId, cancellationToken);

      private static CourseQuizAttemptSaveOutcome ResolveExistingOutcome(
         CourseQuizAttemptResult existing,
         CourseQuizAttemptResult candidate) =>
         existing.IsSameOutcomeAs(candidate)
            ? new(CourseQuizAttemptSaveStatus.AlreadyRecorded, existing)
            : new(CourseQuizAttemptSaveStatus.Conflict, null);

      private static bool InvolvesAttempt(DbUpdateException exception, CourseQuizAttemptResult result) =>
         exception.Entries.Count == 0 || exception.Entries.Any(i => ReferenceEquals(i.Entity, result));

      private static bool IsUniqueConstraintViolation(DbUpdateException exception, CourseQuizAttemptResult result)
      {
         if (!InvolvesAttempt(exception, result))
            return false;

         return exception.InnerException switch
         {
            SqlException sqlException => sqlException.Number is 2601 or 2627,
            DbException dbException when dbException.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException" =>
               dbException.Message.Contains("UNIQUE constraint failed: QuizAttemptResults.AttemptId", StringComparison.Ordinal)
               || dbException.Message.Contains("PRIMARY KEY constraint failed", StringComparison.Ordinal),
            _ => false
         };
      }

      private static bool IsForeignKeyConstraintViolation(DbUpdateException exception, CourseQuizAttemptResult result)
      {
         if (!InvolvesAttempt(exception, result))
            return false;

         return exception.InnerException switch
         {
            SqlException sqlException => sqlException.Number == 547,
            DbException dbException when dbException.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException" =>
               dbException.Message.Contains("FOREIGN KEY constraint failed", StringComparison.Ordinal),
            _ => false
         };
      }

      private Task<bool> QuizExists(int quizId, CancellationToken cancellationToken) =>
         dbContext.Set<CourseQuiz>().AnyAsync(i => i.Id == quizId, cancellationToken);
   }
}
