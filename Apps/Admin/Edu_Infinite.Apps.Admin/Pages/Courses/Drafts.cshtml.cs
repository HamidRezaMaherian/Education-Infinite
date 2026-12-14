using System.Net;
using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Apps.Admin.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Edu_Infinite.Apps.Admin.Pages.Courses
{
   [Authorize]
   public class DraftsModel : PageModel
   {
      private readonly CourseClientService _courses;
      public DraftsModel(CourseClientService courses) => _courses = courses;

      public IReadOnlyList<CourseDraftSummary> Drafts { get; private set; } = Array.Empty<CourseDraftSummary>();
      public int PageNumber { get; private set; }
      public bool HasNextPage { get; private set; }

      public async Task<IActionResult> OnGetAsync(int pageNumber = 1, CancellationToken cancellationToken = default)
      {
         var token = await HttpContext.GetTokenAsync("access_token");
         if (string.IsNullOrEmpty(token))
            return Challenge();

         PageNumber = Math.Clamp(pageNumber, 1, 10000);
         var response = await _courses.ListDrafts(PageNumber, token, cancellationToken);
         if (response.StatusCode == HttpStatusCode.Unauthorized)
            return Challenge();
         if (response.StatusCode == HttpStatusCode.Forbidden)
            return Forbid();
         if (!response.IsSuccessful || response.Data is null)
            return StatusCode(StatusCodes.Status502BadGateway);

         Drafts = response.Data.Take(20).ToArray();
         HasNextPage = response.Data.Count > 20 && PageNumber < 10000;
         return Page();
      }
   }
}
