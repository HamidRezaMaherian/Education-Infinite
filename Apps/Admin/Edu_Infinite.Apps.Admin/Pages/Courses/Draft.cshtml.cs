#nullable enable
using System.Net;
using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Api.Shared.Dtos.Course.Category;
using Edu_Infinite.Apps.Admin.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Edu_Infinite.Apps.Admin.Pages.Courses
{
   [Authorize]
   public class DraftModel : PageModel
   {
      private readonly CourseClientService _courses;

      public DraftModel(CourseClientService courses)
      {
         _courses = courses;
      }

      [BindProperty]
      public CourseDraftInput Course { get; set; } = new();
      public Guid? DraftId { get; private set; }
      public IReadOnlyList<CourseDraftSection> Sections { get; private set; } = Array.Empty<CourseDraftSection>();
      public SelectList? Categories { get; private set; }

      public async Task<IActionResult> OnGetAsync(Guid? id, CancellationToken cancellationToken)
      {
         var token = await HttpContext.GetTokenAsync("access_token");
         if (string.IsNullOrEmpty(token))
            return Challenge();

         DraftId = id;
         if (id is not null)
         {
            var failure = await LoadDraft(id.Value, token, cancellationToken, loadCourse: true);
            if (failure is not null)
               return failure;
         }
         await LoadCategories();
         return Page();
      }

      public async Task<IActionResult> OnPostAsync(Guid? id, CancellationToken cancellationToken)
      {
         var token = await HttpContext.GetTokenAsync("access_token");
         if (string.IsNullOrEmpty(token))
            return Challenge();

         var result = await Save(id, token, cancellationToken);
         if (result is PageResult)
         {
            if (id is not null)
            {
               var failure = await LoadDraft(id.Value, token, cancellationToken, loadCourse: false);
               if (failure is not null)
                  return failure;
            }
            await LoadCategories();
         }
         return result;
      }

      public async Task<IActionResult> OnPostPublishAsync(Guid id, CancellationToken cancellationToken)
      {
         var token = await HttpContext.GetTokenAsync("access_token");
         if (string.IsNullOrEmpty(token))
            return Challenge();

         var response = await _courses.PublishDraft(id, token, cancellationToken);
         if (response.IsSuccessful)
            return RedirectToPage("Drafts");
         if (response.StatusCode == HttpStatusCode.Unauthorized)
            return Challenge();
         if (response.StatusCode == HttpStatusCode.Forbidden)
            return Forbid();
         if (response.StatusCode == HttpStatusCode.NotFound)
            return NotFound();
         if (response.StatusCode != HttpStatusCode.BadRequest)
            return StatusCode(StatusCodes.Status502BadGateway);

         ModelState.Clear(); // This form publishes the saved draft and posts no course details.
         DraftId = id;
         var failure = await LoadDraft(id, token, cancellationToken, loadCourse: true);
         if (failure is not null)
            return failure;

         await LoadCategories();
         ModelState.AddModelError("", "انتشار انجام نشد. مشخصات دوره را کامل کنید و دست‌کم یک سرفصل با محتوای معتبر ذخیره کنید.");
         return Page();
      }

      public async Task<IActionResult> OnPostSectionAsync(Guid id, int sectionId, string name, CancellationToken cancellationToken)
      {
         var token = await HttpContext.GetTokenAsync("access_token");
         if (string.IsNullOrEmpty(token))
            return Challenge();

         // This handler submits its own form, without the course details fields.
         foreach (var key in ModelState.Keys.Where(i => i.StartsWith("Course.", StringComparison.OrdinalIgnoreCase)).ToArray())
            ModelState.Remove(key);

         if (ModelState.IsValid)
         {
            var response = await _courses.SaveDraftSection(id, new CourseDraftSectionName(sectionId, name), token, cancellationToken);
            if (response.IsSuccessful)
               return RedirectToPage("Draft", new { id });
            if (response.StatusCode == HttpStatusCode.Unauthorized)
               return Challenge();
            if (response.StatusCode == HttpStatusCode.Forbidden)
               return Forbid();
         }
         DraftId = id;
         var failure = await LoadDraft(id, token, cancellationToken, loadCourse: true);
         if (failure is not null)
            return failure;
         ModelState.AddModelError("", "ذخیرهٔ سرفصل انجام نشد. نام سرفصل را بررسی کنید.");
         await LoadCategories();
         return Page();
      }

      internal async Task<IActionResult> Save(Guid? id, string token, CancellationToken cancellationToken)
      {
         DraftId = id;
         if (!ModelState.IsValid)
            return Page();

         var response = await _courses.SaveDraft(id, Course, token, cancellationToken);
         if (response.IsSuccessful && (id is not null || response.Data != Guid.Empty))
            return RedirectToPage("Draft", new { id = id ?? response.Data });
         if (response.StatusCode == HttpStatusCode.Unauthorized)
            return Challenge();
         if (response.StatusCode == HttpStatusCode.Forbidden)
            return Forbid();
         if (response.StatusCode == HttpStatusCode.NotFound)
            return NotFound();

         ModelState.AddModelError("", "ذخیرهٔ پیش‌نویس انجام نشد. مشخصات واردشده را بررسی کنید.");
         return Page();
      }

      private async Task<IActionResult?> LoadDraft(Guid id, string token, CancellationToken cancellationToken, bool loadCourse)
      {
         var response = await _courses.GetDraft(id, token, cancellationToken);
         if (response.StatusCode == HttpStatusCode.Unauthorized)
            return Challenge();
         if (response.StatusCode == HttpStatusCode.Forbidden)
            return Forbid();
         if (response.StatusCode == HttpStatusCode.NotFound)
            return NotFound();
         if (!response.IsSuccessful || response.Data is null)
            return StatusCode(StatusCodes.Status502BadGateway);

         if (loadCourse)
            Course = response.Data.Course;
         Sections = response.Data.Sections;
         return null;
      }

      private async Task LoadCategories()
      {
         var categories = await _courses.SearchCourseCategoriesByFilter(new CourseCategoryFilterReqDto { PageNumber = 1, PageSize = 30 });
         Categories = new SelectList(categories, nameof(CourseCategoryDto.Id), nameof(CourseCategoryDto.Name));
      }
   }
}
