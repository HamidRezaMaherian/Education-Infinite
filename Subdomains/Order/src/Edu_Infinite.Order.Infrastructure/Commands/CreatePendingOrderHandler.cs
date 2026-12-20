using Ardalis.Specification;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.Order.Core.Interfaces;
using Edu_Infinite.SharedKernel;
using MediatR;
using Microsoft.AspNetCore.Http;

namespace Edu_Infinite.Order.Infrastructure.Commands
{
   internal record CreatePendingOrder(Guid RequestId, IReadOnlyList<Guid> CourseIds) : IRequest<CheckoutSubmission>;

   internal record CheckoutSubmission(Guid OrderId, bool Replayed);

   internal sealed class CheckoutCartConflictException()
      : Exception("The checkout request ID was already used for a different cart.");

   internal class CreatePendingOrderHandler(
      IHttpContextAccessor context, IQueryRepository<CourseDefinition> courses, IOrderRepository orders)
      : IRequestHandler<CreatePendingOrder, CheckoutSubmission>
   {
      public async Task<CheckoutSubmission> Handle(CreatePendingOrder request, CancellationToken cancellationToken)
      {
         var buyer = CheckoutBuyer.GetRequired(context);
         if (request.RequestId == Guid.Empty)
            throw new ArgumentException("A checkout request ID is required.", nameof(request));
         ArgumentNullException.ThrowIfNull(request.CourseIds);
         var courseIds = request.CourseIds.ToArray();
         if (courseIds.Length == 0 || courseIds.Contains(Guid.Empty) || courseIds.Distinct().Count() != courseIds.Length)
            throw new ArgumentException("The cart must contain distinct, valid course IDs.", nameof(request));

         var existing = await orders.FindCheckoutAsync(buyer.Key, request.RequestId, cancellationToken);
         if (existing is not null)
            return Replay(existing, courseIds);

         var available = await courses.ListAsync(new AvailableCoursesSpec(courseIds), cancellationToken);
         if (available.Count != courseIds.Length)
            throw new ArgumentException("One or more courses in the cart are unavailable.", nameof(request));

         var prices = available.ToDictionary(course => course.Id, course => course.FullPrice);
         var order = OrderDefinition.CreatePending(buyer.UserName, buyer.Key, request.RequestId, prices);
         var (saved, created) = await orders.AddOrGetCheckoutAsync(order, cancellationToken);
         return created ? new CheckoutSubmission(saved.Id, false) : Replay(saved, courseIds);
      }

      private static CheckoutSubmission Replay(OrderDefinition order, Guid[] courseIds)
      {
         if (!courseIds.ToHashSet().SetEquals(order.Items.Select(item => item.ItemId)))
            throw new CheckoutCartConflictException();

         return new CheckoutSubmission(order.Id, true);
      }

      private sealed class AvailableCoursesSpec : Specification<CourseDefinition>
      {
         public AvailableCoursesSpec(Guid[] courseIds)
         {
            Query.Where(course => courseIds.Contains(course.Id) && course.IsActive && !course.IsDraft)
               .AsNoTracking();
         }
      }
   }
}
