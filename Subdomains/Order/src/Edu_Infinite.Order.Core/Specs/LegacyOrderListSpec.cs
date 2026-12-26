using Ardalis.Specification;
using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.SharedKernel.Specifications;

namespace Edu_Infinite.Order.Core.Specs
{
   public class LegacyOrderListSpec : BasePaginationSpec<OrderDefinition>
   {
      public LegacyOrderListSpec(int pageNumber, int pageSize) : base(pageNumber, pageSize)
      {
         Query.Where(order => order.CheckoutBuyerKey == null);
      }
   }
}
