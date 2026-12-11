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
   }
}
