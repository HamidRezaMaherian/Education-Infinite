#nullable enable
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Edu_Infinite.Api.Shared.Dtos.Order;
using Edu_Infinite.Apps.Web.Models;

namespace Edu_Infinite.Apps.Web.Services
{
   public enum CheckoutError { None, SignInRequired, Forbidden, InvalidCart, NotFound, Unavailable }

   public sealed record CheckoutResult<T>(T? Value, CheckoutError Error) where T : class;

   public class CheckoutClientService(IHttpClientFactory clients)
   {
      private const string Route = "/api/checkout/orders";

      public Task<CheckoutResult<CreatedCheckoutOrderDto>> SubmitCart(
         IReadOnlyCollection<ShoppingCartItem> items, CancellationToken cancellationToken = default)
      {
         var ids = new HashSet<Guid>();
         foreach (var item in items)
         {
            if (!Guid.TryParse(item.Id, out var id) || id == Guid.Empty || !ids.Add(id))
               return Task.FromResult(new CheckoutResult<CreatedCheckoutOrderDto>(null, CheckoutError.InvalidCart));
         }

         if (ids.Count == 0)
            return Task.FromResult(new CheckoutResult<CreatedCheckoutOrderDto>(null, CheckoutError.InvalidCart));

         var request = new HttpRequestMessage(HttpMethod.Post, Route)
         {
            Content = JsonContent.Create(new CreateCheckoutOrderRequest { CourseIds = ids.ToArray() })
         };
         return Send<CreatedCheckoutOrderDto>(request, cancellationToken);
      }

      public Task<CheckoutResult<PendingCheckoutOrderDto>> GetOrder(Guid id, CancellationToken cancellationToken = default) =>
         Send<PendingCheckoutOrderDto>(new HttpRequestMessage(HttpMethod.Get, $"{Route}/{id}"), cancellationToken);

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
