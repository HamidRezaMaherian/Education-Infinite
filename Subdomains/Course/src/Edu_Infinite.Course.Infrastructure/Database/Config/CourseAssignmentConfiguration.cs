using Edu_Infinite.Course.Core.Aggregates.Course;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Edu_Infinite.Course.Infrastructure.Database.Config
{
   internal class CourseAssignmentConfiguration : BaseConfiguration<CourseAssignment, int>
   {
      public override void Configure(EntityTypeBuilder<CourseAssignment> builder)
      {
         base.Configure(builder);
         builder.ToTable("Assignments");
         builder.Property(i => i.Title).IsRequired();
         builder.Property(i => i.Instructions).IsRequired();
      }
   }
}
