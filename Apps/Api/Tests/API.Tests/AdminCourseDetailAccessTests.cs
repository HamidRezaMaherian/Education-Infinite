using System.Reflection;
using System.Security.Claims;
using Edu_Infinite.Api.Controllers.Course;
using Edu_Infinite.Api.Shared.Dtos.Course;
using Microsoft.AspNetCore.Authorization;

namespace API.Tests
{
   public class AdminCourseDetailAccessTests
   {
      [Test]
      public void Full_details_require_the_existing_admin_course_policy()
      {
         var controller = typeof(AdminCourseController);
         var action = controller.GetMethod(nameof(AdminCourseController.GetById))!;
         var metadata = controller.GetCustomAttributes(true).Concat(action.GetCustomAttributes(true)).ToArray();
         Assert.That(metadata.OfType<IAllowAnonymous>(), Is.Empty);
         Assert.That(metadata.OfType<IAuthorizeData>().Select(i => i.Policy), Does.Contain(CourseDraftAccess.Policy));
      }

      [Test]
      public void Matching_claims_without_authentication_do_not_grant_access()
      {
         var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
         {
            new Claim("client_id", "admin_web"),
            new Claim("scope", CourseDraftAccess.WriteScope),
            new Claim(ClaimTypes.Role, CourseDraftAccess.Role)
         }));
         Assert.That(CourseDraftAccess.Allows(principal), Is.False);
      }
   }
}
