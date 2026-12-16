using Edu_Infinite.Apps.Web.Models;
using Edu_Infinite.Apps.Web.Services;
using Microsoft.AspNetCore.Components;

namespace Edu_Infinite.Apps.Web.Pages.Order
{
	public partial class ShoppingCart
	{
		[Inject]
		public ShoppingCartService ShoppingCartService { get; set; }
		[Inject]
		public CheckoutClientService Checkout { get; set; }
		[Inject]
		public NavigationManager Navigation { get; set; }

		public List<ShoppingCartItem> CartItems { get; private set; } = [];
		protected bool IsSubmitting { get; private set; }
		protected string CheckoutErrorMessage { get; private set; } = "";

		protected async Task SubmitCheckoutAsync()
		{
			if (IsSubmitting || CartItems.Count == 0)
				return;

			IsSubmitting = true;
			CheckoutErrorMessage = "";
			try
			{
				var result = await Checkout.SubmitCart(CartItems);
				if (result.Value is { Id: var id } && id != Guid.Empty)
					Navigation.NavigateTo($"/checkout/orders/{id}");
				else if (result.Error == CheckoutError.SignInRequired)
					Navigation.NavigateTo("/bff/login?returnUrl=%2Fshoppingcart", forceLoad: true);
				else
					CheckoutErrorMessage = result.Error switch
					{
						CheckoutError.InvalidCart => "ثبت سفارش ممکن نشد. دوره‌های سبد را بررسی کنید.",
						CheckoutError.Forbidden => "این حساب اجازهٔ ثبت سفارش ندارد.",
						CheckoutError.Conflict => "شناسهٔ تلاش قبلی برای سبد دیگری ثبت شده است. برای سبد فعلی دوباره ثبت سفارش را بزنید.",
						_ => "ثبت سفارش ممکن نشد. دوباره تلاش کنید."
					};
			}
			finally
			{
				IsSubmitting = false;
			}
		}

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
