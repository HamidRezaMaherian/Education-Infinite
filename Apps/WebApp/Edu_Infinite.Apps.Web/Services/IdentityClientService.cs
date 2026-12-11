using Edu_Infinite.Identity.Shared.Dtos;
using MediatR;
using RestSharp;
using System.Net.Http.Json;

namespace Edu_Infinite.Apps.Web.Services
{
	public class IdentityClientService
	{
		private readonly HttpClient _client;

		public IdentityClientService(IHttpClientFactory httpClientFac)
		{
         _client = httpClientFac.CreateClient("backend");
      }

      public Task<InstructorDto> GetByUserName(string userName=null)
		{
			return _client.GetFromJsonAsync<InstructorDto>($"/api/Instructor/GetByUserName/{userName}");
		}
	}
}
