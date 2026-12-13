using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Edu_Infinite.Course.Core.Aggregates.Constants;

namespace Edu_Infinite.Api.Shared.Dtos.Course
{
   public static class CourseDraftAccess
   {
      public const string Policy = "ManageCourseDrafts";
      public const string Role = "Administrator";
      public const string WriteScope = "api.course.write";

      public static bool Allows(ClaimsPrincipal user) =>
         user.Identity?.IsAuthenticated == true && user.IsInRole(Role)
         && user.HasClaim("client_id", "admin_web")
         && user.FindAll("scope").Any(i => i.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(WriteScope));
   }

   public class CourseDraftInput
   {
      [Required, StringLength(200)]
      public string Name { get; set; }
      [Required, StringLength(500)]
      public string ShortDescription { get; set; }
      [Required]
      public string Description { get; set; }
      [Range(typeof(decimal), "0", "99999999.99")]
      public decimal FullPrice { get; set; }
      [Required, Url]
      public string MainImage { get; set; }
      [Required, Url]
      public string IntroVideo { get; set; }
      public Guid CategoryId { get; set; }
      [EnumDataType(typeof(SkillLevel))]
      public SkillLevel Level { get; set; }
      public string InstructorUserName { get; set; }
   }

   public record CourseDraftSummary(Guid Id, string Name);
   public enum CourseDraftActivityKind { Document, Video, Quiz, Assignment }

   public class CourseDraftActivity
   {
      public int Id { get; set; }
      [EnumDataType(typeof(CourseDraftActivityKind))]
      public CourseDraftActivityKind Kind { get; set; }
      [Required]
      public string Title { get; set; }
      public string Url { get; set; }
      public float Size { get; set; }
      public string Instructions { get; set; }
      public List<CourseDraftQuestion> Questions { get; set; } = new();
   }

   public class CourseDraftQuestion
   {
      [Required]
      public string Prompt { get; set; }
      [Required]
      public string Options { get; set; }
      [Range(1, int.MaxValue)]
      public int CorrectOption { get; set; } = 1;
   }

   public record CourseDraftSectionName(int Id, string Name);
   public record CourseDraftSection(int Id, string Name, IReadOnlyList<CourseDraftActivity> Activities);
   public record CourseDraftDto(Guid Id, CourseDraftInput Course, IReadOnlyList<CourseDraftSection> Sections);
}
