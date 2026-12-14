using Edu_Infinite.Api.Shared.Dtos.Course;
using RestSharp;

namespace Edu_Infinite.Apps.Admin.Services
{
   public partial class CourseClientService
   {
      private const string DraftResource = "/api/admin/course-drafts";

      internal CourseClientService(RestClient client)
      {
         _client = client;
      }

      public Task<RestResponse<List<CourseDraftSummary>>> ListDrafts(int page, string token, CancellationToken cancellationToken) =>
         _client.ExecuteAsync<List<CourseDraftSummary>>(DraftRequest(DraftResource, token).AddQueryParameter("page", page), cancellationToken);

      public Task<RestResponse<CourseDraftDto>> GetDraft(Guid id, string token, CancellationToken cancellationToken) =>
         _client.ExecuteAsync<CourseDraftDto>(DraftRequest($"{DraftResource}/{id}", token), cancellationToken);

      public Task<RestResponse<Guid>> SaveDraft(Guid? id, CourseDraftInput course, string token, CancellationToken cancellationToken) =>
         _client.ExecuteAsync<Guid>(DraftRequest(id is null ? DraftResource : $"{DraftResource}/{id}", token,
            id is null ? Method.Post : Method.Put).AddJsonBody(course), cancellationToken);

      public Task<RestResponse> SaveDraftSection(Guid id, CourseDraftSectionName section, string token, CancellationToken cancellationToken) =>
         _client.ExecuteAsync(DraftRequest($"{DraftResource}/{id}/sections", token, Method.Put).AddJsonBody(section), cancellationToken);

      public Task<RestResponse> SaveDraftActivity(Guid id, int sectionId, CourseDraftActivity activity, string token,
         CancellationToken cancellationToken) =>
         _client.ExecuteAsync(DraftRequest($"{DraftResource}/{id}/sections/{sectionId}/activities", token, Method.Put)
            .AddJsonBody(activity), cancellationToken);

      public Task<RestResponse> PublishDraft(Guid id, string token, CancellationToken cancellationToken) =>
         _client.ExecuteAsync(DraftRequest($"{DraftResource}/{id}/publish", token, Method.Post), cancellationToken);

      private static RestRequest DraftRequest(string resource, string token, Method method = Method.Get) =>
         new RestRequest(resource, method).AddHeader("Authorization", $"Bearer {token}");
   }
}
