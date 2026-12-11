using Edu_Infinite.Order.Core.Aggregates.Order.Events;
using Edu_Infinite.SharedKernel;
using Edu_Infinite.SharedKernel.Interfaces;

namespace Edu_Infinite.Order.Core.Aggregates.Order
{
   public class OrderDefinition : BaseEntity<Guid>, IAggregateRoot
   {
      public OrderDefinition(int? paymentTrackingNumber, string userName, decimal totalPrice)
      {
         PaymentTrackingNumber = paymentTrackingNumber;
         UserName = userName;
         TotalPrice = totalPrice;
         _items = Enumerable.Empty<OrderItem>().ToList();
      }

      public decimal TotalPrice { get; private set; }

      public int? PaymentTrackingNumber { get; private set; }

      public string UserName { get; private set; }

      private IList<OrderItem> _items;
      public ICollection<OrderItem> Items => _items.AsReadOnly();

      public OrderDefinition AddItem(OrderItem item)
      {
         //_valiator.ValidateNewSection(this, section);
         _items.Add(item);
         _events.Add(new NewOrderItemAddedEvent(item, Id));
         return this;
      }
      public OrderDefinition SetPaymentTrackingNumber(int paymentTrackingNumber)
      {
         PaymentTrackingNumber ??= paymentTrackingNumber;
         return this;
      }
      public void SaveCourse()
      {
         _events.Add(new EntitySavedEvent<OrderDefinition>(this));
      }
   }
}
