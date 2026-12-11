using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Api.Shared.Dtos.Course.Category;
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
      public Task<CourseDetailsDto> GetCourseFullInfo(string id)
      {
         return _client.GetFromJsonAsync<CourseDetailsDto>($"/Course/GetById/{id}");
      }
   }
}
