using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Course.Infrastructure.Database.ValueGenerators;
using Edu_Infinite.SharedKernel.ValueObjects;

namespace Edu_Infinite.Course.Infrastructure.Database.Config
{
	internal class CourseContentConfiguration : BaseConfiguration<CourseContent, int>
   {
      public override void Configure(EntityTypeBuilder<CourseContent> builder)
      {
         base.Configure(builder);
         builder.Property(i => i.Title).IsRequired();
         // Track changes to the complete stored reference, including its scheme and port.
         var referenceComparer = new ValueComparer<Blob>(
            (left, right) => string.Equals(left == null ? null : left.ToString(),
               right == null ? null : right.ToString(), StringComparison.Ordinal),
            blob => StringComparer.Ordinal.GetHashCode(blob.ToString()),
            blob => blob);
         builder.Property(i => i.Content)
                .HasConversion(new BlobValueConverter(), referenceComparer)
                .IsRequired();
         builder.HasOne<CourseSection>().WithMany(i => i.Contents).HasForeignKey(i => i.SectionId).IsRequired();
      }
   }
}
