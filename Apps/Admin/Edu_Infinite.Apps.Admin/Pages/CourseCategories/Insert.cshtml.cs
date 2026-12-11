using AutoMapper;
using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Api.Shared.Dtos.Course.Category;
using Edu_Infinite.Apps.Admin.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;

namespace Edu_Infinite.Apps.Admin.Pages.CourseCategories
{
	public class InsertModel : PageModel
	{
		private readonly IMapper _mapper;
		private readonly CourseClientService _service;

		public InsertModel(IMapper mapper, CourseClientService service)
		{
			_mapper = mapper;
			_service = service;
		}

		[BindProperty]
		public CourseCategoryViewModel CourseCategory { get; set; }
		public IEnumerable<CourseCategoryDto> ParentCategories { get; set; }

		public async Task OnGetAsync()
		{
			ParentCategories = await _service.SearchCourseCategoriesByFilter(new CourseCategoryFilterReqDto() { PageNumber = 1, PageSize = 30 });
		}

		public async Task<IActionResult> OnPostAsync()
		{
			if (!ModelState.IsValid)
				return Page();
			var categoryCreateDto=new CourseCategoryCreateReqDto();
			var category = _mapper.Map<CourseCategoryCreateReqDto>(CourseCategory);
			await _service.AddCourseCategory(category);
			return RedirectToPage("List");
		}
	}
	public class CourseCategoryViewModel
	{
		public Guid Id { get; set; } // Used for updates or identifying the entity.

		[Required(ErrorMessage = "لطفاً نام دسته‌بندی را وارد کنید.")]
		[StringLength(100, ErrorMessage = "نام دسته‌بندی باید حداکثر {1} کاراکتر باشد.")]
		public string Name { get; set; }

		[Display(Name = "دسته‌بندی والد")]
		public Guid? ParentId { get; set; } // Nullable for categories without parents.
	}

}
