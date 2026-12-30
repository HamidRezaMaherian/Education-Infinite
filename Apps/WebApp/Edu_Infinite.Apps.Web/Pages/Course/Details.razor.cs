#nullable enable
using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Apps.Web.Services;
using Microsoft.AspNetCore.Components;
using System.Text.Json;

namespace Edu_Infinite.Apps.Web.Pages.Course
{
	public partial class Details
	{
		protected CourseDetailsDto CourseDetails { get; set; } = CourseDetailsDto.EmptyObj();
		private PublicCourseOutlineDto? Outline { get; set; }
		private bool IsLoading { get; set; } = true;
		private int ActiveTab { get; set; } = 1;
		private int _loadVersion;
		[Inject]
		private CourseClientService CourseClientService { get; set; } = null!;
		[Inject]
		private IdentityClientService IdentityClientService { get; set; } = null!;
		[Inject]
		public ShoppingCartService ShoppingCartService { get; set; } = null!;
		[Inject]
		public NavigationManager NavManager { get; set; } = null!;

		[Parameter]
		public string Id { get; set; } = string.Empty;
		public string GetVideoUrl(string video)
		{
			//return "https://localhost:44341/api/video/stream/Arcane.mkv";
			//Console.WriteLine($"{CourseClientService.RootUrl}/api/video/stream/{Path.GetFileName(video)}");
			return $"{CourseClientService.RootUrl}/api/video/stream/{Path.GetFileName(video)}";
		}
      protected override async Task OnParametersSetAsync()
      {
         var version = ++_loadVersion;
         Outline = null;
         CourseDetails = CourseDetailsDto.EmptyObj();
         ActiveTab = 1;
         IsLoading = Guid.TryParse(Id, out var courseId) && courseId != Guid.Empty;
         if (!IsLoading)
            return;

         PublicCourseOutlineDto? outline;
         try
         {
            outline = await CourseClientService.GetCourseOutlineAsync(courseId);
         }
         catch (Exception error) when (error is HttpRequestException or JsonException or OperationCanceledException)
         {
            outline = null;
         }

         // A route change can finish loading before this request completes.
         if (version != _loadVersion)
            return;

         IsLoading = false;
         if (outline?.Definition is null || outline.Sections is null)
            return;

         Outline = outline;
         CourseDetails.Definition = outline.Definition;
         if (string.IsNullOrWhiteSpace(outline.Definition.InstructorUserName))
            return;

         StateHasChanged();
         try
         {
            var instructor = await IdentityClientService.GetByUserName(outline.Definition.InstructorUserName);
            if (version == _loadVersion && instructor is not null)
               CourseDetails.Instructor = instructor;
         }
         catch (Exception error) when (error is HttpRequestException or JsonException or OperationCanceledException)
         {
            // The public outline can be displayed without an instructor profile.
         }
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
