using Edu_Infinite.SharedKernel;

namespace Edu_Infinite.Course.Core.Aggregates.Course
{
   public class CourseQuiz : BaseEntity<int>
   {
      private CourseQuiz()
      {
      }

      public CourseQuiz(string title, IReadOnlyList<CourseQuizQuestion> questions)
      {
         ArgumentException.ThrowIfNullOrWhiteSpace(title);
         ArgumentNullException.ThrowIfNull(questions);
         if (questions.Count == 0 || questions.Any(i => i is null))
            throw new ArgumentException("A quiz requires at least one question and cannot contain empty questions.", nameof(questions));

         Title = title;
         Questions = Array.AsReadOnly(questions.ToArray());
      }

      internal void ApplyDraftEdit(CourseQuiz edit)
      {
         Title = edit.Title;
         Questions = edit.Questions;
      }

      public CourseQuizScore Score(IReadOnlyList<int> selectedOptionIndexes)
      {
         ArgumentNullException.ThrowIfNull(selectedOptionIndexes);

         if (Questions is null || Questions.Count == 0 || Questions.Any(question => question is null))
            throw new InvalidOperationException("Cannot score a quiz without valid questions.");

         if (selectedOptionIndexes.Count != Questions.Count)
            throw new ArgumentException(
               $"Expected exactly {Questions.Count} selected options, but received {selectedOptionIndexes.Count}.",
               nameof(selectedOptionIndexes));

         var correctAnswerCount = 0;

         for (var i = 0; i < Questions.Count; i++)
         {
            var question = Questions[i];
            var selectedOptionIndex = selectedOptionIndexes[i];

            if (selectedOptionIndex < 0 || selectedOptionIndex >= question.Options.Count)
               throw new ArgumentOutOfRangeException(
                  nameof(selectedOptionIndexes),
                  selectedOptionIndex,
                  $"Selected option index {selectedOptionIndex} is out of range for question {i}.");

            if (selectedOptionIndex == question.CorrectOptionIndex)
               correctAnswerCount++;
         }

         var score = Math.Round(
            correctAnswerCount * 100m / Questions.Count,
            2,
            MidpointRounding.AwayFromZero);

         return new CourseQuizScore(Questions.Count, correctAnswerCount, score);
      }

      public int SectionId { get; internal set; }
      public string Title { get; private set; } = null!;
      public IReadOnlyList<CourseQuizQuestion> Questions { get; private set; } = Array.Empty<CourseQuizQuestion>();
   }
}
