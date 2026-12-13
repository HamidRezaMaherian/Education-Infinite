namespace Edu_Infinite.Course.Core.Aggregates.Course
{
   public sealed class CourseQuizQuestion
   {
      public CourseQuizQuestion(string prompt, IReadOnlyList<string> options, int correctOptionIndex)
      {
         ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
         ArgumentNullException.ThrowIfNull(options);
         if (options.Count < 2 || options.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("A question requires at least two non-empty options.", nameof(options));

         var optionTexts = options.Select(i => i.Trim()).ToArray();
         if (optionTexts.Distinct(StringComparer.OrdinalIgnoreCase).Count() != optionTexts.Length)
            throw new ArgumentException("Question options must be distinct.", nameof(options));

         ArgumentOutOfRangeException.ThrowIfNegative(correctOptionIndex);
         ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(correctOptionIndex, optionTexts.Length);

         Prompt = prompt;
         Options = Array.AsReadOnly(optionTexts);
         CorrectOptionIndex = correctOptionIndex;
      }

      public string Prompt { get; }
      public IReadOnlyList<string> Options { get; }
      public int CorrectOptionIndex { get; }
   }
}
