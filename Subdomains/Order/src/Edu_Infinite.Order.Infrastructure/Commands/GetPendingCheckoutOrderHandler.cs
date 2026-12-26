using Ardalis.Specification;
using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.Order.Core.Interfaces;
using MediatR;
using Microsoft.AspNetCore.Http;

namespace Edu_Infinite.Order.Infrastructure.Commands
{
   internal record GetPendingCheckoutOrder(Guid OrderId) : IRequest<PendingCheckoutOrder?>;

   internal record PendingCheckoutOrder(Guid Id, decimal TotalPrice);

   internal class GetPendingCheckoutOrderHandler(IHttpContextAccessor context, IOrderRepository orders)
      : IRequestHandler<GetPendingCheckoutOrder, PendingCheckoutOrder?>
   {
      public Task<PendingCheckoutOrder?> Handle(GetPendingCheckoutOrder request, CancellationToken cancellationToken)
      {
         var buyer = CheckoutBuyer.GetRequired(context);
         return orders.SingleOrDefaultAsync(new OwnedPendingCheckoutOrderSpec(request.OrderId, buyer.Key), cancellationToken);
      }

      private sealed class OwnedPendingCheckoutOrderSpec : SingleResultSpecification<OrderDefinition, PendingCheckoutOrder>
      {
         public OwnedPendingCheckoutOrderSpec(Guid orderId, string buyerKey)
         {
            Query.Where(order => order.Id == orderId && order.CheckoutBuyerKey == buyerKey
               && order.PaymentTrackingNumber == null);
            Query.Select(order => new PendingCheckoutOrder(order.Id, order.TotalPrice));
         }
      }
   }
}
