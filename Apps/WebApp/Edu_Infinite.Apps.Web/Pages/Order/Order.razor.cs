using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Api.Shared.Dtos.Order;
using Edu_Infinite.Apps.Web.Models;
using Edu_Infinite.Apps.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.Text.Json;

namespace Edu_Infinite.Apps.Web.Pages.Order
{
	public partial class Order
	{
		[Inject]
		public ShoppingCartService ShoppingCartService { get; set; }
		[Inject]
		public IJSRuntime JSRuntime { get; set; }
		public List<ShoppingCartItem> CartItems { get; private set; }
		protected PaymentDefinition PaymentModel { get; set; }
		protected override async Task OnInitializedAsync()
		{
			PaymentModel = new PaymentDefinition
			{
				Amount = CartItems.Sum(i => i.FullPrice),
				SelectedGateway = Api.Shared.Constants.Gateways.ParbadVirtual,
				GenerateTrackingNumberAutomatically = false,
				TrackingNumber = Random.Shared.Next(1, 1000000)
			};
			try
			{
				CartItems = await ShoppingCartService.GetCartItemsAsync();
			}
			catch
			{
				CartItems = [];
			}

			await base.OnInitializedAsync();
		}
		protected async Task HandleSubmittion()
		{
			// Serialize model to JSON for JavaScript
			var json = JsonSerializer.Serialize(PaymentModel);
			await JSRuntime.InvokeVoidAsync("submitFormViaPost", json, "https://localhost:44341/payment/pay");
		}
	}
}
