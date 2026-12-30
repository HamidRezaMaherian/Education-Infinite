using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Api.Shared.Dtos.Course.Category;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Web;

namespace Edu_Infinite.Apps.Web.Services
{
   public class CourseClientService
   {
      private readonly HttpClient _client;

      public CourseClientService(IHttpClientFactory httpClientFac)
      {
         _client = httpClientFac.CreateClient("backend");
      }
      public string RootUrl { get; private set; }
      public Task<ICollection<CourseDefinitionDto>> SearchCoursesByFilter(CourseFilterReqDto filterReqDto)
      {
         var request = new UriBuilder { Path = "/api/Course/Filter" };
         var query = HttpUtility.ParseQueryString(request.Query);

         foreach (var prop in typeof(CourseFilterReqDto).GetProperties())
            if (prop.GetValue(filterReqDto)?.ToString() is not null)
               query[prop.Name] = prop.GetValue(filterReqDto)?.ToString();

         request.Query = query.ToString();
         return _client.GetFromJsonAsync<ICollection<CourseDefinitionDto>>(request.ToString());
      }
      public Task<ICollection<CourseCategoryDto>> SearchCourseCategoriesByFilter(CourseCategoryFilterReqDto filterReqDto)
      {
         var request = new UriBuilder { Path = "/api/CourseCategory/Filter" };
         var query = HttpUtility.ParseQueryString(request.Query);
         foreach (var prop in typeof(CourseCategoryFilterReqDto).GetProperties())
            if (prop.GetValue(filterReqDto)?.ToString() is not null)
               query[prop.Name] = prop.GetValue(filterReqDto)?.ToString();

         request.Query = query.ToString();
         return _client.GetFromJsonAsync<ICollection<CourseCategoryDto>>(request.Uri.PathAndQuery);
      }
#nullable enable
      public async Task<PublicCourseOutlineDto?> GetCourseOutlineAsync(Guid id)
      {
         using var response = await _client.GetAsync($"/api/course/outline/{id:D}");
         if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

         response.EnsureSuccessStatusCode();
         return await response.Content.ReadFromJsonAsync<PublicCourseOutlineDto>();
      }
   }
}
