#nullable enable

namespace Edu_Infinite.Course.Core.Interfaces
{
   /// <summary>
   /// Read-only, learner-safe projection of a published course quiz.
   /// Preserves authoritative question and zero-based option order without exposing domain entities or answer keys.
   /// </summary>
   public sealed class LearnerCourseQuiz
   {
      public LearnerCourseQuiz(int quizId, string title, IReadOnlyList<LearnerCourseQuizQuestion> questions)
      {
         ArgumentOutOfRangeException.ThrowIfLessThan(quizId, 1);
         ArgumentException.ThrowIfNullOrWhiteSpace(title);
         ArgumentNullException.ThrowIfNull(questions);

         var items = questions.ToArray();
         if (items.Length == 0 || items.Any(question => question is null))
            throw new ArgumentException(
               "A learner quiz requires at least one question and cannot contain empty questions.",
               nameof(questions));

         QuizId = quizId;
         Title = title;
         Questions = Array.AsReadOnly(items);
      }

      public int QuizId { get; }
      public string Title { get; }
      public IReadOnlyList<LearnerCourseQuizQuestion> Questions { get; }
   }

   /// <summary>
   /// Read-only, learner-safe quiz question containing only the prompt and ordered zero-based option texts.
   /// </summary>
   public sealed class LearnerCourseQuizQuestion
   {
      public LearnerCourseQuizQuestion(string prompt, IReadOnlyList<string> options)
      {
         ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
         ArgumentNullException.ThrowIfNull(options);

         var items = options.ToArray();
         if (items.Length < 2 || items.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException(
               "A learner quiz question requires at least two non-empty options.",
               nameof(options));

         Prompt = prompt;
         Options = Array.AsReadOnly(items);
      }

      public string Prompt { get; }
      public IReadOnlyList<string> Options { get; }
   }
}
