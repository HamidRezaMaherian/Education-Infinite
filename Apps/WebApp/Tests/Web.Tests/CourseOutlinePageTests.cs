using System.Net;
using System.Net.Http.Json;
using Edu_Infinite.Apps.Web.Pages.Course;
using Edu_Infinite.Apps.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Web.Tests;

public class CourseOutlinePageTests
{
   private static readonly Guid CourseId = Guid.Parse("08a147e3-2caa-4b74-80d8-8789ed0477d1");

   [Test]
   public async Task Course_page_loads_then_renders_ordered_titles_without_lesson_links()
   {
      var response = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
      using var handler = new OutlineHandler(() => response.Task);
      await using var services = CreateServices(handler);
      await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

      await renderer.Dispatcher.InvokeAsync(async () =>
      {
         var page = renderer.BeginRenderingComponent<Details>(RouteParameters());
         Assert.That(page.ToHtmlString(), Does.Contain("در حال بارگیری دوره").And.Contain("role=\"status\""));
         response.SetResult(new HttpResponseMessage(HttpStatusCode.OK)
         {
            Content = JsonContent.Create(new
            {
               definition = new { id = CourseId, name = "Synthetic course" },
               sections = new[]
               {
                  new { name = "Second alphabetically", contents = new object[]
                  {
                     new { title = "Warmup", content = "https://example.invalid/private.mp4" },
                     new { title = "Answers", content = "https://example.invalid/private.pdf" }
                  } },
                  new { name = "First alphabetically", contents = Array.Empty<object>() }
               }
            })
         });
         await page.QuiescenceTask;
         var html = page.ToHtmlString();
         var outline = html.Split("-tab-item-2", StringSplitOptions.None)[1]
            .Split("-tab-item-3", StringSplitOptions.None)[0];
         Assert.Multiple(() =>
         {
            Assert.That(outline, Does.Match("(?s)Second alphabetically.*Warmup.*Answers.*First alphabetically"));
            Assert.That(outline, Does.Not.Contain("href="));
            Assert.That(outline, Does.Not.Contain("example.invalid"));
            Assert.That(handler.Paths, Is.EqualTo(new[] { $"/api/course/outline/{CourseId:D}" }));
         });
      });
   }

   [TestCase(HttpStatusCode.NotFound)]
   [TestCase(HttpStatusCode.ServiceUnavailable)]
   public async Task Unavailable_outline_renders_status_and_makes_no_fallback_request(HttpStatusCode status)
   {
      using var handler = new OutlineHandler(() => Task.FromResult(new HttpResponseMessage(status)));
      var html = await RenderAsync(handler);
      Assert.Multiple(() =>
      {
         Assert.That(html, Does.Contain("این دوره در دسترس نیست.").And.Contain("role=\"status\""));
         Assert.That(html, Does.Not.Contain("-tab-item-2"));
         Assert.That(handler.Paths, Is.EqualTo(new[] { $"/api/course/outline/{CourseId:D}" }));
      });
   }

   [Test]
   public async Task Published_course_with_no_sections_renders_the_empty_outline()
   {
      using var handler = new OutlineHandler(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
         Content = JsonContent.Create(new { definition = new { id = CourseId, name = "Empty course" }, sections = Array.Empty<object>() })
      }));
      var html = await RenderAsync(handler);
      Assert.That(html, Does.Contain("Empty course").And.Contain("هنوز سرفصلی برای این دوره منتشر نشده است."));
   }

   private static async Task<string> RenderAsync(OutlineHandler handler)
   {
      await using var services = CreateServices(handler);
      await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
      return await renderer.Dispatcher.InvokeAsync(async () =>
         (await renderer.RenderComponentAsync<Details>(RouteParameters())).ToHtmlString());
   }

   private static ParameterView RouteParameters() =>
      ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Details.Id)] = CourseId.ToString() });

   private static ServiceProvider CreateServices(OutlineHandler handler)
   {
      var services = new ServiceCollection();
      services.AddLogging();
      services.AddSingleton(new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("https://example.invalid") });
      services.AddSingleton<IHttpClientFactory, ClientFactory>();
      services.AddSingleton<CourseClientService>();
      services.AddSingleton<IdentityClientService>();
      services.AddSingleton(new ShoppingCartService(null!, null!));
      services.AddSingleton<NavigationManager, TestNavigation>();
      return services.BuildServiceProvider();
   }

   private sealed class ClientFactory(HttpClient client) : IHttpClientFactory
   {
      public HttpClient CreateClient(string name) => client;
   }

   private sealed class TestNavigation : NavigationManager
   {
      public TestNavigation() => Initialize("https://example.invalid/", $"https://example.invalid/courses/details/{CourseId:D}");
   }

   private sealed class OutlineHandler(Func<Task<HttpResponseMessage>> getResponse) : HttpMessageHandler
   {
      public List<string> Paths { get; } = [];

      protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
      {
         Paths.Add(request.RequestUri!.AbsolutePath);
         return getResponse();
      }
   }
}
