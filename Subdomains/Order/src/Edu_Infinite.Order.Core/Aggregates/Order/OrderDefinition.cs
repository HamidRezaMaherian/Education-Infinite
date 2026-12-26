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

      public static OrderDefinition CreatePending(string userName, string checkoutBuyerKey, Guid checkoutRequestId,
         IReadOnlyDictionary<Guid, decimal> coursePrices)
      {
         ArgumentException.ThrowIfNullOrWhiteSpace(userName);
         ArgumentException.ThrowIfNullOrWhiteSpace(checkoutBuyerKey);
         if (checkoutRequestId == Guid.Empty)
            throw new ArgumentException("A checkout request ID is required.", nameof(checkoutRequestId));
         ArgumentNullException.ThrowIfNull(coursePrices);
         if (coursePrices.Count == 0 || coursePrices.ContainsKey(Guid.Empty))
            throw new ArgumentException("An order requires at least one valid course ID.", nameof(coursePrices));

         // decimal(20,2) covers the sum of int.MaxValue courses priced at the catalog maximum (decimal(10,2)).
         const decimal maxTotalPrice = 999_999_999_999_999_999.99m;
         var totalPrice = 0m;
         foreach (var price in coursePrices.Values)
         {
            if (price < 0 || price != decimal.Round(price, 2) || price > maxTotalPrice - totalPrice)
               throw new ArgumentException("The cart total cannot be stored without changing the price.", nameof(coursePrices));

            totalPrice += price;
         }

         var order = new OrderDefinition(null, userName, totalPrice)
         {
            CheckoutBuyerKey = checkoutBuyerKey,
            CheckoutRequestId = checkoutRequestId
         };
         foreach (var courseId in coursePrices.Keys)
            order._items.Add(new OrderItem { ItemId = courseId });

         return order;
      }

      public decimal TotalPrice { get; private set; }

      public int? PaymentTrackingNumber { get; private set; }

      public string UserName { get; private set; }

#nullable enable annotations
      public string? CheckoutBuyerKey { get; private set; }
#nullable restore annotations
      public Guid? CheckoutRequestId { get; private set; }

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
