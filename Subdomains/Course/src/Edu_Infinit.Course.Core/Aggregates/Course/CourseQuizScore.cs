namespace Edu_Infinite.Course.Core.Aggregates.Course
{
   public sealed record CourseQuizScore
   {
      public CourseQuizScore(int totalQuestionCount, int correctAnswerCount)
      {
         ArgumentOutOfRangeException.ThrowIfLessThan(totalQuestionCount, 1);
         ArgumentOutOfRangeException.ThrowIfNegative(correctAnswerCount);
         ArgumentOutOfRangeException.ThrowIfGreaterThan(correctAnswerCount, totalQuestionCount);

         TotalQuestionCount = totalQuestionCount;
         CorrectAnswerCount = correctAnswerCount;
         Score = Math.Round(
            correctAnswerCount * 100m / totalQuestionCount,
            2,
            MidpointRounding.AwayFromZero);
      }

      public int TotalQuestionCount { get; }
      public int CorrectAnswerCount { get; }
      public decimal Score { get; }
   }
}
