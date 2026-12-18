using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.Order.Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Edu_Infinite.Order.Infrastructure.Database.Repositories
{
   internal class OrderRepository : EfRepository<OrderDefinition>, IOrderRepository
   {
      private readonly DbContext dbContext;

      public OrderRepository(OrderAppDbContext dbContext) : base(dbContext)
      {
         this.dbContext = dbContext;
      }

      public Task<OrderDefinition?> FindCheckoutAsync(string buyerKey, Guid requestId, CancellationToken cancellationToken) =>
         dbContext.Set<OrderDefinition>().AsNoTracking().Include(order => order.Items)
            .SingleOrDefaultAsync(order => order.CheckoutBuyerKey == buyerKey && order.CheckoutRequestId == requestId,
               cancellationToken);

      public async Task<(OrderDefinition Order, bool Created)> AddOrGetCheckoutAsync(
         OrderDefinition order, CancellationToken cancellationToken)
      {
         if (order.CheckoutBuyerKey is null || order.CheckoutRequestId is not Guid requestId)
            throw new ArgumentException("A checkout order must have an owner and request ID.", nameof(order));

         try
         {
            return (await AddAsync(order, cancellationToken), true);
         }
         catch (DbUpdateException)
         {
            // SaveChanges rolls back the graph. Remove the failed entries before checking for a concurrent winner.
            foreach (var item in order.Items.ToArray())
               dbContext.Entry(item).State = EntityState.Detached;
            dbContext.Entry(order).State = EntityState.Detached;

            var existing = await FindCheckoutAsync(order.CheckoutBuyerKey, requestId, cancellationToken);
            if (existing is null)
               throw;

            return (existing, false);
         }
      }

      public async Task<OrderItem> AddOrderItem(OrderItem item, CancellationToken cancellationToken = default)
      {
         var res = await dbContext.Set<OrderItem>().AddAsync(item);
         await dbContext.SaveChangesAsync(cancellationToken);
         return res.Entity;
      }
   }
}
