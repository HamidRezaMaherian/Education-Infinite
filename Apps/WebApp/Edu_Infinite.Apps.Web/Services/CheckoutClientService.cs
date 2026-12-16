#nullable enable
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Edu_Infinite.Api.Shared.Dtos.Order;
using Edu_Infinite.Apps.Web.Models;
using Microsoft.JSInterop;

namespace Edu_Infinite.Apps.Web.Services
{
   public enum CheckoutError { None, SignInRequired, Forbidden, InvalidCart, Conflict, NotFound, Unavailable }

   public sealed record CheckoutResult<T>(T? Value, CheckoutError Error) where T : class;

   public class CheckoutClientService(IHttpClientFactory clients, IJSRuntime browser)
   {
      private const string Route = "/api/checkout/orders";
      private const string AttemptKey = "checkoutAttempt";

      private sealed record CartAttempt(Guid RequestId, Guid[] CourseIds);

      public async Task<CheckoutResult<CreatedCheckoutOrderDto>> SubmitCart(
         IReadOnlyCollection<ShoppingCartItem> items, CancellationToken cancellationToken = default)
      {
         var ids = new HashSet<Guid>();
         foreach (var item in items)
         {
            if (!Guid.TryParse(item.Id, out var id) || id == Guid.Empty || !ids.Add(id))
               return new CheckoutResult<CreatedCheckoutOrderDto>(null, CheckoutError.InvalidCart);
         }

         if (ids.Count == 0)
            return new CheckoutResult<CreatedCheckoutOrderDto>(null, CheckoutError.InvalidCart);

         var courseIds = ids.Order().ToArray();
         CartAttempt attempt;
         try
         {
            var saved = await ReadAttempt(cancellationToken);
            if (saved is { RequestId: var key, CourseIds: not null } && key != Guid.Empty && courseIds.SequenceEqual(saved.CourseIds))
            {
               attempt = saved;
            }
            else
            {
               attempt = new CartAttempt(Guid.NewGuid(), courseIds);
               await browser.InvokeVoidAsync("sessionStorage.setItem", cancellationToken, AttemptKey, JsonSerializer.Serialize(attempt));
            }
         }
         catch (JSException)
         {
            return new CheckoutResult<CreatedCheckoutOrderDto>(null, CheckoutError.Unavailable);
         }

         var request = new HttpRequestMessage(HttpMethod.Post, Route)
         {
            Content = JsonContent.Create(new CreateCheckoutOrderRequest { RequestId = attempt.RequestId, CourseIds = courseIds })
         };
         var result = await Send<CreatedCheckoutOrderDto>(request, cancellationToken);
         if ((result.Value is { Id: var orderId } && orderId != Guid.Empty) || result.Error == CheckoutError.Conflict)
            await ForgetAttempt(attempt.RequestId, cancellationToken);

         return result;
      }

      public Task<CheckoutResult<PendingCheckoutOrderDto>> GetOrder(Guid id, CancellationToken cancellationToken = default) =>
         Send<PendingCheckoutOrderDto>(new HttpRequestMessage(HttpMethod.Get, $"{Route}/{id}"), cancellationToken);

      private async Task<CartAttempt?> ReadAttempt(CancellationToken cancellationToken)
      {
         var json = await browser.InvokeAsync<string?>("sessionStorage.getItem", cancellationToken, AttemptKey);
         try
         {
            return json is null ? null : JsonSerializer.Deserialize<CartAttempt>(json);
         }
         catch (JsonException)
         {
            return null;
         }
      }

      private async Task ForgetAttempt(Guid requestId, CancellationToken cancellationToken)
      {
         try
         {
            if ((await ReadAttempt(cancellationToken))?.RequestId == requestId)
               await browser.InvokeVoidAsync("sessionStorage.removeItem", cancellationToken, AttemptKey);
         }
         catch (JSException)
         {
            // The saved key can still be replayed safely if browser storage becomes unavailable.
         }
      }

      private async Task<CheckoutResult<T>> Send<T>(HttpRequestMessage request, CancellationToken cancellationToken) where T : class
      {
         using (request)
         using (var client = clients.CreateClient("backend"))
         {
            try
            {
               using var response = await client.SendAsync(request, cancellationToken);
               if (!response.IsSuccessStatusCode)
               {
                  var error = response.StatusCode switch
                  {
                     HttpStatusCode.Unauthorized => CheckoutError.SignInRequired,
                     HttpStatusCode.Forbidden => CheckoutError.Forbidden,
                     HttpStatusCode.BadRequest => CheckoutError.InvalidCart,
                     HttpStatusCode.Conflict => CheckoutError.Conflict,
                     HttpStatusCode.NotFound => CheckoutError.NotFound,
                     _ => CheckoutError.Unavailable
                  };
                  return new CheckoutResult<T>(null, error);
               }

               var result = await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken);
               return result is null
                  ? new CheckoutResult<T>(null, CheckoutError.Unavailable)
                  : new CheckoutResult<T>(result, CheckoutError.None);
            }
            catch (Exception error) when (error is HttpRequestException or JsonException or NotSupportedException
               || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
               return new CheckoutResult<T>(null, CheckoutError.Unavailable);
            }
         }
      }
   }
}
