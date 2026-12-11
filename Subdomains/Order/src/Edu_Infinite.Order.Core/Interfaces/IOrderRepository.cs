using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.SharedKernel.Interfaces;

namespace Edu_Infinite.Order.Core.Interfaces
{
   public interface IOrderRepository : IRepository<OrderDefinition>
   {
      Task<OrderItem> AddOrderItem(OrderItem item, CancellationToken cancellationToken = default);
   }
}
