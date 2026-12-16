using Edu_Infinite.Api.Shared.Dtos.Order;
using Edu_Infinite.Order.Infrastructure.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Edu_Infinite.Api.Controllers.Order
{
   [ApiController]
   [Authorize(Policy = Policy)]
   [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
   [Route("api/checkout/orders")]
   public class CheckoutOrdersController(ISender sender) : ControllerBase
   {
      public const string Policy = "StudentCheckout";

      [HttpPost]
      public async Task<ActionResult<CreatedCheckoutOrderDto>> Create(CreateCheckoutOrderRequest request, CancellationToken cancellationToken)
      {
         try
         {
            var id = await sender.Send(new CreatePendingOrder(request.CourseIds), cancellationToken);
            return CreatedAtAction(nameof(Get), new { id }, new CreatedCheckoutOrderDto(id));
         }
         catch (UnauthorizedAccessException)
         {
            return Forbid();
         }
         catch (ArgumentException)
         {
            return BadRequest();
         }
      }

      [HttpGet("{id:guid}")]
      public async Task<ActionResult<PendingCheckoutOrderDto>> Get(Guid id, CancellationToken cancellationToken)
      {
         try
         {
            var order = await sender.Send(new GetPendingCheckoutOrder(id), cancellationToken);
            if (order is null)
               return NotFound();

            return new PendingCheckoutOrderDto(order.Id, order.TotalPrice);
         }
         catch (UnauthorizedAccessException)
         {
            return Forbid();
         }
      }
   }
}
