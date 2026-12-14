#nullable enable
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
   [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
   public class DraftContentModel : PageModel
   {
      private readonly CourseClientService _courses;
      public DraftContentModel(CourseClientService courses) => _courses = courses;

      [BindProperty]
      public CourseDraftActivity Activity { get; set; } = new();

      public Guid DraftId { get; private set; }
      public int SectionId { get; private set; }

      public async Task<IActionResult> OnGetAsync(Guid id, int sectionId, CourseDraftActivityKind kind, int activityId,
         CancellationToken cancellationToken)
      {
         if (!Enum.IsDefined(kind))
            return NotFound();

         var token = await HttpContext.GetTokenAsync("access_token");
         if (string.IsNullOrEmpty(token))
            return Challenge();

         DraftId = id;
         SectionId = sectionId;
         var response = await _courses.GetDraft(id, token, cancellationToken);
         if (!response.IsSuccessful || response.Data is null)
            return Failure(response.StatusCode);

         var section = response.Data.Sections.SingleOrDefault(i => i.Id == sectionId);
         if (section is null)
            return NotFound();
         if (activityId != 0)
         {
            var activity = section.Activities.SingleOrDefault(i => i.Id == activityId && i.Kind == kind);
            if (activity is null)
               return NotFound();
            Activity = activity;
         }
         else
         {
            Activity = new CourseDraftActivity { Kind = kind };
            if (kind == CourseDraftActivityKind.Quiz)
               Activity.Questions.Add(new CourseDraftQuestion());
         }
         return Page();
      }

      public async Task<IActionResult> OnPostAsync(Guid id, int sectionId, CancellationToken cancellationToken)
      {
         var token = await HttpContext.GetTokenAsync("access_token");
         if (string.IsNullOrEmpty(token))
            return Challenge();

         DraftId = id;
         SectionId = sectionId;
         if (!ModelState.IsValid)
            return Page();

         var response = await _courses.SaveDraftActivity(id, sectionId, Activity, token, cancellationToken);
         if (response.IsSuccessful)
            return RedirectToPage("Draft", new { id });
         if (response.StatusCode != HttpStatusCode.BadRequest)
            return Failure(response.StatusCode);

         ModelState.AddModelError("", "ذخیرهٔ محتوا انجام نشد. عنوان، لینک، گزینه‌ها یا دستور تمرین را بررسی کنید.");
         return Page();
      }

      private IActionResult Failure(HttpStatusCode status) => status switch
      {
         HttpStatusCode.Unauthorized => Challenge(),
         HttpStatusCode.Forbidden => Forbid(),
         HttpStatusCode.NotFound => NotFound(),
         _ => StatusCode(StatusCodes.Status502BadGateway)
      };
   }
}
