namespace Edu_Infinite.Course.Infrastructure.Database;

internal sealed class LearnerLessonCompletion
{
   public LearnerLessonCompletion(string learnerId, int lessonId)
   {
      LearnerId = learnerId;
      LessonId = lessonId;
   }

   public string LearnerId { get; private set; }
   public int LessonId { get; private set; }
}
