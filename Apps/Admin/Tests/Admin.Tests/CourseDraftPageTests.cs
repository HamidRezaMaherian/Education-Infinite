using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Edu_Infinite.Api.Shared.Dtos.Course;
using Edu_Infinite.Apps.Admin.Pages.Courses;
using Edu_Infinite.Apps.Admin.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using RestSharp;

namespace Admin.Tests;

public class CourseDraftPageTests
{
    [Test]
    public async Task Create_redirects_to_the_draft_editor_and_sends_the_current_bearer_token()
    {
        var id = Guid.NewGuid();
        using var transport = new DraftTransport(HttpStatusCode.Created, JsonSerializer.Serialize(id));
        using var client = CreateClient(transport);
        var page = new DraftModel(new CourseClientService(client)) { Course = Input() };

        using var services = new ServiceCollection().AddSingleton<IAuthenticationService, DraftAuthentication>().BuildServiceProvider();
        page.PageContext = DraftContext(services);

        var result = (RedirectToPageResult)await page.OnPostAsync(null, default);

        Assert.That(result.PageName, Is.EqualTo("Draft"));
        Assert.That(result.RouteValues!["id"], Is.EqualTo(id));
        Assert.That(transport.Method, Is.EqualTo(HttpMethod.Post));
        Assert.That(transport.Uri!.AbsolutePath, Is.EqualTo("/api/admin/course-drafts"));
        Assert.That(transport.Token, Is.EqualTo("synthetic-token"));
    }

    [Test]
    public async Task Edit_uses_put_and_preserves_a_server_validation_error()
    {
        using var transport = new DraftTransport(HttpStatusCode.BadRequest, "{}");
        using var client = CreateClient(transport);
        var page = new DraftModel(new CourseClientService(client)) { Course = Input() };
        var id = Guid.NewGuid();

        var result = await page.Save(id, "synthetic-token", default);

        Assert.That(result, Is.TypeOf<Microsoft.AspNetCore.Mvc.RazorPages.PageResult>());
        Assert.That(page.ModelState.IsValid, Is.False);
        Assert.That(transport.Method, Is.EqualTo(HttpMethod.Put));
        Assert.That(transport.Uri!.AbsolutePath, Is.EqualTo($"/api/admin/course-drafts/{id}"));
    }

    [Test]
    public async Task Assignment_form_posts_to_the_selected_draft_and_section()
    {
        using var transport = new DraftTransport(HttpStatusCode.NoContent, "");
        using var client = CreateClient(transport);
        using var services = new ServiceCollection().AddSingleton<IAuthenticationService, DraftAuthentication>().BuildServiceProvider();
        var page = new DraftContentModel(new CourseClientService(client))
        {
            PageContext = DraftContext(services),
            Activity = new CourseDraftActivity
            {
                Kind = CourseDraftActivityKind.Assignment, Title = "Practice", Instructions = "Compare the examples."
            }
        };
        var id = Guid.NewGuid();

        var result = (RedirectToPageResult)await page.OnPostAsync(id, 12, default);

        Assert.That(result.PageName, Is.EqualTo("Draft"));
        Assert.That(transport.Uri!.AbsolutePath, Is.EqualTo($"/api/admin/course-drafts/{id}/sections/12/activities"));
        Assert.That(transport.Token, Is.EqualTo("synthetic-token"));
        Assert.That(transport.Body, Does.Contain("Compare the examples."));
    }

    private static PageContext DraftContext(IServiceProvider services) => new(
        new ActionContext(new DefaultHttpContext { RequestServices = services }, new RouteData(), new PageActionDescriptor()));

    private sealed class DraftAuthentication : IAuthenticationService
    {
        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme)
        {
            var properties = new AuthenticationProperties();
            properties.StoreTokens(new[] { new AuthenticationToken { Name = "access_token", Value = "synthetic-token" } });
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity("test")), properties, "test");
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }

        public Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
        public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
        public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal, AuthenticationProperties? properties) => Task.CompletedTask;
        public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
    }

    [TestCase("admin_web", "api.course.write", true, true)]
    [TestCase("admin_web", "openid api.course.write", true, true)]
    [TestCase("admin_web", "api.course.read", true, false)]
    [TestCase("admin_web", "api.course.write", false, false)]
    [TestCase("client_web_host", "api.course.write", true, false)]
    public void Draft_access_requires_the_admin_client_write_scope_and_administrator_role(string client, string scope,
        bool administrator, bool allowed)
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("client_id", client),
            new Claim("scope", scope),
            new Claim(ClaimTypes.Role, administrator ? "Administrator" : "Student")
        }, "test"));

        Assert.That(CourseDraftAccess.Allows(user), Is.EqualTo(allowed));
    }

    private static CourseDraftInput Input() => new()
    {
        Name = "Synthetic course", ShortDescription = "Summary", Description = "Description",
        MainImage = "https://example.invalid/cover.png", IntroVideo = "https://example.invalid/intro.mp4",
        CategoryId = Guid.NewGuid(), InstructorUserName = "instructor"
    };

    private static RestClient CreateClient(HttpMessageHandler handler) => new(
        new RestClientOptions("https://example.invalid") { ConfigureMessageHandler = _ => handler });

    private sealed class DraftTransport(HttpStatusCode status, string json) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public Uri? Uri { get; private set; }
        public string? Token { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            Uri = request.RequestUri;
            Token = request.Headers.Authorization?.Parameter;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        }
    }
}
