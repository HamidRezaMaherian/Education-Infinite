using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Api.Shared.Dtos.Course.Category;
using RestSharp;
using System.Reflection;
using static System.Net.WebRequestMethods;

namespace Edu_Infinite.Apps.Web.Services
{
	public class CourseClientService
	{
		private readonly RestClient _client;

		public CourseClientService(IConfiguration configuration)
		{
			RootUrl = "https://localhost:44341";
			var options = new RestClientOptions(RootUrl);

			_client = new RestClient(options);

		}
		public string RootUrl { get; private set; }
		public Task<ICollection<CourseDefinitionDto>> SearchCoursesByFilter(CourseFilterReqDto filterReqDto)
		{
			var request = new RestRequest("/api/Course/Filter");
			foreach (var prop in typeof(CourseFilterReqDto).GetProperties())
				if (prop.GetValue(filterReqDto)?.ToString() is not null)
					request.AddQueryParameter(prop.Name, prop.GetValue(filterReqDto)?.ToString());
			return _client.GetAsync<ICollection<CourseDefinitionDto>>(request);
		}
		public Task<ICollection<CourseCategoryDto>> SearchCourseCategoriesByFilter(CourseCategoryFilterReqDto filterReqDto)
		{
			var request = new RestRequest("/api/CourseCategory/Filter");
			foreach (var prop in typeof(CourseCategoryFilterReqDto).GetProperties())
				request.AddQueryParameter(prop.Name, prop.GetValue(filterReqDto)!.ToString());
			return _client.GetAsync<ICollection<CourseCategoryDto>>(request);
		}
		public Task<CourseDetailsDto> GetCourseFullInfo(string id)
		{
			var request = new RestRequest($"/api/Course/GetById/{id}");
			return _client.GetAsync<CourseDetailsDto>(request);
		}
	}
}
