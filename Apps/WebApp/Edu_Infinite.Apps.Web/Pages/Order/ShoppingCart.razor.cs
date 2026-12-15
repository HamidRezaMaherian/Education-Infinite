using Edu_Infinite.Api.Shared.Dtos.Order;
using Edu_Infinite.Apps.Web.Models;
using Edu_Infinite.Apps.Web.Services;
using Microsoft.AspNetCore.Components;

namespace Edu_Infinite.Apps.Web.Pages.Order
{
	public partial class ShoppingCart
	{
		[Inject]
		public ShoppingCartService ShoppingCartService { get; set; }
		public List<ShoppingCartItem> CartItems { get; private set; }
		protected override async Task OnInitializedAsync()
		{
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
      protected async Task RemoveCartItem(string cartItemId)
      {
         await ShoppingCartService.RemoveItemFromCartAsync(cartItemId);
         CartItems = CartItems.Where(i => i.Id != cartItemId).ToList();
      }
      protected CreateOrderDto CreateOrderPayload()
      {
         var payload = new CreateOrderDto() { OrderItems = new List<OrderItemDto>() };
         foreach (var item in CartItems)
         {
            payload.OrderItems.Add(new OrderItemDto { ItemId = item.Id });
         }
         return payload;
      }
   }
}
