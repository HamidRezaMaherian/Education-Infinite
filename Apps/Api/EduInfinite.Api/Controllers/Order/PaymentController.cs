using Edu_Infinite.Api.Shared.Dtos.Order;
using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Parbad;
using Parbad.AspNetCore;

namespace Edu_Infinite.Api.Controllers.Order;

public class PaymentController : Controller
{
   private readonly IOnlinePayment _onlinePayment;
   private readonly IEntityEventPublisher eventPublisher;

   public PaymentController(IOnlinePayment onlinePayment, IEntityEventPublisher eventPublisher)
   {
      _onlinePayment = onlinePayment;
      this.eventPublisher = eventPublisher;
   }

   [HttpGet]
   public IActionResult Pay()
   {
      return View(new PaymentDefinition());
   }

   [HttpPost]
   [Authorize]
   public async Task<IActionResult> Pay(PaymentDefinition viewModel)
   {
      var callbackUrl = Url.Action("Verify", "Payment", null, Request.Scheme);

      var result = await _onlinePayment.RequestAsync(invoice =>
                                                     {
                                                        invoice
                                                             .SetAmount(viewModel.Amount)
                                                             .SetCallbackUrl(callbackUrl)
                                                             .SetGateway(viewModel.SelectedGateway.ToString());

                                                        if (viewModel.GenerateTrackingNumberAutomatically)
                                                        {
                                                           invoice.UseAutoIncrementTrackingNumber();
                                                        }
                                                        else
                                                        {
                                                           invoice.SetTrackingNumber(viewModel.TrackingNumber);
                                                        }
                                                     });

      // Note: Save the result.TrackingNumber in your database.
      var orderDefinition = new OrderDefinition((int)result.TrackingNumber, HttpContext.User.Identity!.Name, result.Amount);
      orderDefinition.SaveCourse();
      await eventPublisher.Publish(orderDefinition);


      if (result.IsSucceed)
      {
         return result.GatewayTransporter.TransportToGateway();
      }

      return View("PayRequestError", result);
   }

   [HttpGet, HttpPost]
   public async Task<IActionResult> Verify()
   {
      var invoice = await _onlinePayment.FetchAsync();

      // Check if the invoice is new or it's already processed before.
      if (invoice.Status == PaymentFetchResultStatus.AlreadyProcessed)
      {
         // You can also see if the invoice is already verified before.
         var isAlreadyVerified = invoice.IsAlreadyVerified;

         return Content("The payment is already processed before.");
      }

      // This is an example of cancelling an invoice when you think that the payment process must be stopped.
      if (!Is_There_Still_Product_In_Shop(invoice.TrackingNumber))
      {
         var cancelResult = await _onlinePayment.CancelAsync(invoice, cancellationReason: "Sorry, We have no more products to sell.");

         return View("CancelResult", cancelResult);
      }

      var verifyResult = await _onlinePayment.VerifyAsync(invoice);

      // Note: Save the verifyResult.TransactionCode in your database.

      return RedirectPermanent("");
   }

   [HttpGet]
   public IActionResult Refund()
   {
      return View();
   }

   [HttpPost]
   public async Task<IActionResult> Refund(RefundModel viewModel)
   {
      var result = await _onlinePayment.RefundCompletelyAsync(viewModel.TrackingNumber);

      return View("RefundResult", result);
   }

   private static bool Is_There_Still_Product_In_Shop(long trackingNumber)
   {
      // Yes, we still have products :)

      return true;
   }
}
