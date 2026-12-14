using System.Text.Json;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Edu_Infinite.Course.Infrastructure.Database.Config
{
   internal class CourseQuizConfiguration : BaseConfiguration<CourseQuiz, int>
   {
      public override void Configure(EntityTypeBuilder<CourseQuiz> builder)
      {
         base.Configure(builder);
         builder.ToTable("Quizzes");
         builder.Property(i => i.Title).IsRequired();
         builder.Property(i => i.Questions).IsRequired().HasConversion(
            questions => JsonSerializer.Serialize(questions, (JsonSerializerOptions?)null),
            json => Array.AsReadOnly(JsonSerializer.Deserialize<CourseQuizQuestion[]>(json, (JsonSerializerOptions?)null)!),
            new ValueComparer<IReadOnlyList<CourseQuizQuestion>>(
               (left, right) => ReferenceEquals(left, right),
               questions => questions.GetHashCode(),
               questions => questions));
      }
   }
}
