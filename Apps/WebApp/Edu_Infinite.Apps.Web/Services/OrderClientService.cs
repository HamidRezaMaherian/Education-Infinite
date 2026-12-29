using Edu_Infinite.Api.Shared.Dtos.Order;
using System.Net.Http.Json;

namespace Edu_Infinite.Apps.Web.Services
{
   public class OrderClientService
   {
      private readonly HttpClient _client;

      public OrderClientService(IHttpClientFactory httpClientFac)
      {
         _client = httpClientFac.CreateClient("backend");
         RootUrl = _client.BaseAddress!.AbsoluteUri!.ToString();
      }
      public string RootUrl { get; private set; }
      public Task<HttpResponseMessage> CreateOrder(CreateOrderDto payload)
      {
         return _client.PostAsJsonAsync($"/api/Order/Create", payload);
      }
      public Task<OrderResponseDto> GetOrder(string orderId)
      {
         return _client.GetFromJsonAsync<OrderResponseDto>($"/api/Order/Get/{orderId}");
      }
      public async Task<string> GetPayment(PaymentDefinition payment)
      {
         var result = await _client.PostAsJsonAsync($"/payment/pay", payment);
         return await result.Content.ReadAsStringAsync();
      }
   }
}
