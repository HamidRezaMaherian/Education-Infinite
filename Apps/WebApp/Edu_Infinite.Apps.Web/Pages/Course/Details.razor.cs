using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Apps.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Edu_Infinite.Apps.Web.Pages.Course
{
	public partial class Details
	{
		protected CourseDetailsDto CourseDetails { get; set; } = CourseDetailsDto.EmptyObj();
		[Inject]
		private CourseClientService CourseClientService { get; set; }
		[Inject]
		private IdentityClientService IdentityClientService { get; set; }
		[Inject]
		public ShoppingCartService ShoppingCartService { get; set; }
		[Inject]
		public IJSRuntime JsRuntime { get; set; }
		[Inject]
		public NavigationManager NavManager { get; set; }

		[Parameter]
		public string Id { get; set; }
		public string GetVideoUrl(string video)
		{
			//return "https://localhost:44341/api/video/stream/Arcane.mkv";
			//Console.WriteLine($"{CourseClientService.RootUrl}/api/video/stream/{Path.GetFileName(video)}");
			return $"{CourseClientService.RootUrl}/api/video/stream/{Path.GetFileName(video)}";
		}
		protected override async Task OnInitializedAsync()
		{
			try
			{
				CourseDetails = await CourseClientService.GetCourseFullInfo(Id);
				CourseDetails.Instructor = await IdentityClientService.GetByUserName(CourseDetails.Definition.InstructorUserName);
			}
			catch
			{
				CourseDetails = CourseDetailsDto.EmptyObj();
			}
			await base.OnInitializedAsync();
		}
		protected override async Task OnAfterRenderAsync(bool firstRender)
		{
			if (firstRender)
			{
				//var ext = Path.GetExtension(CourseDetails.Definition.IntroVideo).ToLower();
				//string type = ext switch
				//{
				//	".mp4" => "video/mp4",
				//	".webm" => "video/webm",
				//	".ogg" => "video/ogg",
				//	".mkv" => "video/x-matroska",
				//	_ => "application/octet-stream"
				//};
				//await JsRuntime.InvokeVoidAsync("initVideoPlayer", "my-video", GetVideoUrl(CourseDetails.Definition.IntroVideo), type);
			}
			await base.OnAfterRenderAsync(firstRender);
		}
		private async Task AddToCartAsync()
		{
			await ShoppingCartService.AddItemToCartAsync(new Models.ShoppingCartItem()
			{
				Id = CourseDetails.Definition.Id,
				CategoryName = CourseDetails.Definition.CategoryName,
				FullPrice = CourseDetails.Definition.FullPrice,
				MainImage = CourseDetails.Definition.MainImage,
				Name = CourseDetails.Definition.Name,
				Rate = CourseDetails.Definition.Rate
			});
			NavManager.Refresh(true);
		}
	}
}
