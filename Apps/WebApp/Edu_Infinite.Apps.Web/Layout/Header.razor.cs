using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Api.Shared.Dtos.Course.Category;
using Edu_Infinite.Apps.Web.Models;
using Edu_Infinite.Apps.Web.Services;
using Microsoft.AspNetCore.Components;

namespace Edu_Infinite.Apps.Web.Layout
{
	public partial class Header
	{

		[Inject]
		protected CourseClientService CourseClientService { get; set; }
		[Inject]
		public ShoppingCartService ShoppingCartService { get; set; }
		private List<ShoppingCartItem> _shoppingCartItems { get; set; } = [];
		public IEnumerable<CourseCategoryDto> CourseCategories { get; set; } = [];
		[Inject]
		public NavigationManager NavManager { get; set; }
		protected async Task RemoveCartItem(string cartItemId)
		{
			await ShoppingCartService.RemoveItemFromCartAsync(cartItemId);
			_shoppingCartItems = _shoppingCartItems.Where(i => i.Id != cartItemId).ToList();
		}

      protected override async Task OnInitializedAsync()
		{
			try
			{
				CourseCategories = await CourseClientService.SearchCourseCategoriesByFilter(new CourseCategoryFilterReqDto() { PageNumber = 1, PageSize = 10 });
			}
			catch 
			{
				CourseCategories = [];
			}
			base.OnInitialized();
		}
      protected override async Task OnAfterRenderAsync(bool firstRender)
      {
			if(firstRender)
				_shoppingCartItems = await ShoppingCartService.GetCartItemsAsync();
         await base.OnAfterRenderAsync(firstRender);
      }
		protected void Navigate(string path)
		{
			NavManager.NavigateTo($"/{path}", true);
		}
	}
}
