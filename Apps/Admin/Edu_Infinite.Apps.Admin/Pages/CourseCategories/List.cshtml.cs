using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Api.Shared.Dtos.Course.Category;
using Edu_Infinite.Apps.Admin.Common.Models;
using Edu_Infinite.Apps.Admin.Pages.CourseCategories;
using Edu_Infinite.Apps.Admin.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

public class CourseCategoryListModel : PageModel
{
   [BindProperty]
   public ListViewModel<CourseCategoryDto> ListViewModel { get; private set; }
   private readonly CourseClientService _courseClientService;
   public CourseCategoryListModel(CourseClientService courseClientService)
   {
      _courseClientService = courseClientService;
   }
   [BindProperty]
   public ICollection<CourseCategoryDto> Categories { get; set; }

   public async Task OnGet()
   {
      Categories = await _courseClientService.SearchCourseCategoriesByFilter(new CourseCategoryFilterReqDto() { PageNumber = 1, PageSize = 10 });
      ListViewModel = new ListViewModel<CourseCategoryDto>(Categories);

      ListViewModel.AddColumn("Name", "نام");
   }
}
