#nullable enable annotations
using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.SharedKernel.Interfaces;

namespace Edu_Infinite.Order.Core.Interfaces
{
   public interface IOrderRepository : IRepository<OrderDefinition>
   {
      Task<OrderDefinition?> FindCheckoutAsync(string buyerKey, Guid requestId, CancellationToken cancellationToken);
      Task<(OrderDefinition Order, bool Created)> AddOrGetCheckoutAsync(OrderDefinition order, CancellationToken cancellationToken);
      Task<OrderItem> AddOrderItem(OrderItem item, CancellationToken cancellationToken = default);
   }
}
