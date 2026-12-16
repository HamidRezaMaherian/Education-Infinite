using Ardalis.Specification;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.Order.Core.Interfaces;
using Edu_Infinite.SharedKernel;
using MediatR;
using Microsoft.AspNetCore.Http;

namespace Edu_Infinite.Order.Infrastructure.Commands
{
   internal record CreatePendingOrder(IReadOnlyList<Guid> CourseIds) : IRequest<Guid>;

   internal class CreatePendingOrderHandler(
      IHttpContextAccessor context, IQueryRepository<CourseDefinition> courses, IOrderRepository orders)
      : IRequestHandler<CreatePendingOrder, Guid>
   {
      public async Task<Guid> Handle(CreatePendingOrder request, CancellationToken cancellationToken)
      {
         var buyer = CheckoutBuyer.GetRequired(context);
         ArgumentNullException.ThrowIfNull(request.CourseIds);
         var courseIds = request.CourseIds.ToArray();
         if (courseIds.Length == 0 || courseIds.Contains(Guid.Empty) || courseIds.Distinct().Count() != courseIds.Length)
            throw new ArgumentException("The cart must contain distinct, valid course IDs.", nameof(request));

         var available = await courses.ListAsync(new AvailableCoursesSpec(courseIds), cancellationToken);
         if (available.Count != courseIds.Length)
            throw new ArgumentException("One or more courses in the cart are unavailable.", nameof(request));

         var prices = available.ToDictionary(course => course.Id, course => course.FullPrice);
         var order = OrderDefinition.CreatePending(buyer.UserName, buyer.Key, prices);
         var saved = await orders.AddAsync(order, cancellationToken);
         return saved.Id;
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
