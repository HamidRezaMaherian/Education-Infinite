using Edu_Infinite.Course.Core.Aggregates.Course;

namespace Edu_Infinite.Course.Core.Interfaces
{
   public enum CourseQuizAttemptSaveStatus
   {
      /// <summary>The attempt was stored for the first time.</summary>
      Created,
      /// <summary>An identical attempt was already stored; nothing was written.</summary>
      AlreadyRecorded,
      /// <summary>The attempt identity is already used by a different result; the original is kept and not disclosed.</summary>
      Conflict,
      /// <summary>The referenced quiz does not exist.</summary>
      QuizNotFound
   }

   /// <param name="Result">The stored result for <see cref="CourseQuizAttemptSaveStatus.Created"/> and
   /// <see cref="CourseQuizAttemptSaveStatus.AlreadyRecorded"/>; otherwise null.</param>
   public sealed record CourseQuizAttemptSaveOutcome(CourseQuizAttemptSaveStatus Status, CourseQuizAttemptResult? Result);

   public interface ICourseQuizAttemptResultRepository
   {
      /// <summary>Stores the result once per attempt identity. Existing results are never overwritten.</summary>
      Task<CourseQuizAttemptSaveOutcome> SaveAsync(CourseQuizAttemptResult result, CancellationToken cancellationToken = default);

      /// <summary>Returns the attempt only when it belongs to the given learner subject.</summary>
      Task<CourseQuizAttemptResult?> GetAsync(Guid attemptId, string learnerSubject, CancellationToken cancellationToken = default);
   }
}
