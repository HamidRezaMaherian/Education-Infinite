using System.ComponentModel.DataAnnotations;

namespace Edu_Infinite.Api.Shared.Dtos.Order
{
   public sealed class CreateCheckoutOrderRequest
   {
      [Required]
      public Guid[] CourseIds { get; init; } = Array.Empty<Guid>();
   }

   public sealed record CreatedCheckoutOrderDto(Guid Id);

   public sealed record PendingCheckoutOrderDto(Guid Id, decimal TotalPrice);
}
