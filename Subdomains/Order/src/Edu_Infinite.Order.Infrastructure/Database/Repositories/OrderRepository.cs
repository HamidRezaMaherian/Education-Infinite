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

      public async Task<OrderItem> AddOrderItem(OrderItem item, CancellationToken cancellationToken = default)
      {
         var res = await dbContext.Set<OrderItem>().AddAsync(item);
         await dbContext.SaveChangesAsync(cancellationToken);
         return res.Entity;
      }
   }
}
