namespace Edu_Infinite.Course.Core.Aggregates.Course
{
   public sealed record CourseQuizScore
   {
      public CourseQuizScore(int totalQuestionCount, int correctAnswerCount, decimal score)
      {
         ArgumentOutOfRangeException.ThrowIfLessThan(totalQuestionCount, 1);
         ArgumentOutOfRangeException.ThrowIfNegative(correctAnswerCount);
         ArgumentOutOfRangeException.ThrowIfGreaterThan(correctAnswerCount, totalQuestionCount);
         ArgumentOutOfRangeException.ThrowIfNegative(score);
         ArgumentOutOfRangeException.ThrowIfGreaterThan(score, 100m);

         TotalQuestionCount = totalQuestionCount;
         CorrectAnswerCount = correctAnswerCount;
         Score = score;
      }

      public int TotalQuestionCount { get; }
      public int CorrectAnswerCount { get; }
      public decimal Score { get; }
   }
}
