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
            var submission = await sender.Send(new CreatePendingOrder(request.RequestId, request.CourseIds), cancellationToken);
            var response = new CreatedCheckoutOrderDto(submission.OrderId);
            if (submission.Replayed)
               return Ok(response);

            return CreatedAtAction(nameof(Get), new { id = submission.OrderId }, response);
         }
         catch (UnauthorizedAccessException)
         {
            return Forbid();
         }
         catch (CheckoutCartConflictException)
         {
            return Conflict();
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
