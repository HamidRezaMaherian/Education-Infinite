#nullable enable

namespace Edu_Infinite.Course.Core.Interfaces
{
   /// <summary>
   /// Internal read-only Course query for retrieving one visible, published learner-facing quiz
   /// scoped by course, section and quiz identity.
   /// Callers at the application boundary must verify learner entitlement before invoking this query.
   /// </summary>
   public interface ILearnerCourseQuizQuery
   {
      /// <summary>
      /// Returns the learner-safe quiz when <paramref name="courseId"/>, <paramref name="sectionId"/> and
      /// <paramref name="quizId"/> form an active, non-deleted, published course/section/quiz relationship;
      /// otherwise <see langword="null"/>.
      /// </summary>
      Task<LearnerCourseQuiz?> GetAsync(
         Guid courseId,
         int sectionId,
         int quizId,
         CancellationToken cancellationToken = default);
   }
}
