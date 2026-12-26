using Edu_Infinite.Course.Infrastructure.Database.Config;
using Edu_Infinite.Order.Core.Aggregates.Order;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Edu_Infinite.Order.Infrastructure.Database.Config
{
   internal class OrderDefinitionConfiguration : BaseConfiguration<OrderDefinition, Guid>
   {
      public override void Configure(EntityTypeBuilder<OrderDefinition> builder)
      {
         base.Configure(builder);
         builder.Property(i => i.TotalPrice).HasPrecision(20, 2).IsRequired();
         builder.Property(i => i.PaymentTrackingNumber);
         builder.Property(i => i.CheckoutBuyerKey).HasMaxLength(64).IsUnicode(false);
         builder.HasIndex(i => new { i.CheckoutBuyerKey, i.CheckoutRequestId }).IsUnique();
         builder.HasMany<OrderItem>(i => i.Items).WithOne().HasForeignKey(i => i.OrderId);
      }
   }
}
