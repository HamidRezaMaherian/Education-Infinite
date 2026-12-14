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

      public int SectionId { get; internal set; }
      public string Title { get; private set; } = null!;
      public IReadOnlyList<CourseQuizQuestion> Questions { get; private set; } = Array.Empty<CourseQuizQuestion>();
   }
}
