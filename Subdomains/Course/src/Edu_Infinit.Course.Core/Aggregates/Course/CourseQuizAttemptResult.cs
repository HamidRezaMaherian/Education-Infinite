namespace Edu_Infinite.Course.Core.Aggregates.Course
{
   /// <summary>
   /// Immutable record of one learner's scored single-choice quiz attempt.
   /// Only validated counts are stored; the percentage is always derived through <see cref="CourseQuizScore"/>.
   /// The result carries no question content, options or answer keys.
   /// </summary>
   public sealed class CourseQuizAttemptResult
   {
      public const int LearnerSubjectMaxLength = 450;

      private CourseQuizAttemptResult()
      {
      }

      private CourseQuizAttemptResult(Guid attemptId, int quizId, string learnerSubject, CourseQuizScore score, DateTime attemptedAtUtc)
      {
         if (attemptId == Guid.Empty)
            throw new ArgumentException("An attempt requires a non-empty identity.", nameof(attemptId));
         ArgumentOutOfRangeException.ThrowIfLessThan(quizId, 1);
         ValidateLearnerSubject(learnerSubject);
         ArgumentNullException.ThrowIfNull(score);
         if (attemptedAtUtc.Kind != DateTimeKind.Utc || attemptedAtUtc == DateTime.MinValue)
            throw new ArgumentException("The attempt timestamp must be a UTC value.", nameof(attemptedAtUtc));

         AttemptId = attemptId;
         QuizId = quizId;
         LearnerSubject = learnerSubject;
         TotalQuestionCount = score.TotalQuestionCount;
         CorrectAnswerCount = score.CorrectAnswerCount;
         AttemptedAtUtc = attemptedAtUtc;
      }

      /// <summary>
      /// Scores the submitted answers with the authoritative <see cref="CourseQuiz.Score"/> behavior and records the result.
      /// The learner subject is expected from a trusted, already authenticated boundary; only its shape is validated here.
      /// Raw answers are not retained.
      /// </summary>
      public static CourseQuizAttemptResult Record(
         Guid attemptId,
         CourseQuiz quiz,
         string learnerSubject,
         IReadOnlyList<int> selectedOptionIndexes,
         DateTime attemptedAtUtc)
      {
         ArgumentNullException.ThrowIfNull(quiz);
         if (quiz.Id < 1)
            throw new ArgumentException("Attempts can only be recorded for a persisted quiz.", nameof(quiz));

         return new CourseQuizAttemptResult(attemptId, quiz.Id, learnerSubject, quiz.Score(selectedOptionIndexes), attemptedAtUtc);
      }

      public Guid AttemptId { get; private set; }
      public int QuizId { get; private set; }
      public string LearnerSubject { get; private set; } = null!;
      public int TotalQuestionCount { get; private set; }
      public int CorrectAnswerCount { get; private set; }
      public DateTime AttemptedAtUtc { get; private set; }

      /// <summary>Reconstructs the score from the stored counts, revalidating them on every read.</summary>
      public CourseQuizScore Score => new(TotalQuestionCount, CorrectAnswerCount);

      /// <summary>True when <paramref name="other"/> records exactly the same attempt outcome.</summary>
      public bool IsSameOutcomeAs(CourseQuizAttemptResult other)
      {
         ArgumentNullException.ThrowIfNull(other);
         return AttemptId == other.AttemptId
            && QuizId == other.QuizId
            && string.Equals(LearnerSubject, other.LearnerSubject, StringComparison.Ordinal)
            && TotalQuestionCount == other.TotalQuestionCount
            && CorrectAnswerCount == other.CorrectAnswerCount
            && AttemptedAtUtc == other.AttemptedAtUtc;
      }

      // Mirrors the shape accepted by the API LearnerSubject resolver without depending on authentication.
      private static void ValidateLearnerSubject(string learnerSubject)
      {
         ArgumentException.ThrowIfNullOrWhiteSpace(learnerSubject);
         if (learnerSubject.Length > LearnerSubjectMaxLength || learnerSubject.EndsWith(' '))
            throw new ArgumentException("The learner subject has an invalid shape.", nameof(learnerSubject));
      }
   }
}
