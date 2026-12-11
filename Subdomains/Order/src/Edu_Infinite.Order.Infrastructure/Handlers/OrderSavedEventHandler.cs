using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.Order.Core.Interfaces;
using Edu_Infinite.SharedKernel;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Edu_Infinite.Order.Infrastructure.Handlers
{
   internal class OrderSavedEventHandler : IRequestHandler<EntitySavedEvent<OrderDefinition>, TransactionResult<OrderDefinition>>
   {
      private readonly IOrderRepository repository;

      public OrderSavedEventHandler(IServiceProvider provider)
      {
         repository = provider.CreateScope().ServiceProvider.GetService<IOrderRepository>()!;
      }
      public async Task<TransactionResult<OrderDefinition>> Handle(EntitySavedEvent<OrderDefinition> request, CancellationToken cancellationToken)
      {
         var transactionRes = new TransactionResult<OrderDefinition>();
         foreach (var item in request.Entity.Items ?? [])
         {
            await repository.AddOrderItem(item);
         }
         transactionRes.Model = await repository.AddAsync(request.Entity, cancellationToken);
         transactionRes.IsSuccessfull = true;
         return transactionRes;
      }
   }
}
