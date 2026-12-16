using System.Net;
using System.Text;
using System.Text.Json;
using Duende.Bff;
using Duende.Bff.Yarp;
using Duende.Bff.Blazor.Client;
using Edu_Infinite.Apps.Web.Models;
using Edu_Infinite.Apps.Web.Pages.Order;
using Edu_Infinite.Apps.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Yarp.ReverseProxy.Configuration;

namespace Web.Checkout.Tests;

public class CheckoutFlowTests
{
    [Test]
    public async Task Cart_submits_only_course_ids_and_navigates_to_the_pending_order()
    {
        var courseId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        using var transport = new CheckoutTransport(HttpStatusCode.Created, $$"""{"id":"{{orderId}}"}""");
        var navigation = new CheckoutNavigation();
        using var services = MakeServices(transport, navigation);
        var page = MakeCart(services, navigation, courseId);

        await page.Submit();

        using var json = JsonDocument.Parse(transport.Body!);
        Assert.Multiple(() =>
        {
            Assert.That(transport.Path, Is.EqualTo("/api/checkout/orders"));
            Assert.That(transport.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(transport.Csrf, Is.EqualTo("1"));
            Assert.That(json.RootElement.EnumerateObject().Select(i => i.Name), Is.EqualTo(new[] { "courseIds" }));
            Assert.That(json.RootElement.GetProperty("courseIds")[0].GetGuid(), Is.EqualTo(courseId));
            Assert.That(navigation.Target, Is.EqualTo($"/checkout/orders/{orderId}"));
            Assert.That(page.CartItems.Single().Id, Is.EqualTo(courseId.ToString()));
        });
    }

    [TestCase(HttpStatusCode.BadRequest)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    public async Task A_failed_checkout_preserves_the_cart_and_shows_an_error(HttpStatusCode status)
    {
        var courseId = Guid.NewGuid();
        using var transport = new CheckoutTransport(status, "untrusted server response");
        var navigation = new CheckoutNavigation();
        using var services = MakeServices(transport, navigation);
        var page = MakeCart(services, navigation, courseId);

        await page.Submit();

        Assert.That(page.CartItems.Single().Id, Is.EqualTo(courseId.ToString()));
        Assert.That(page.Error, Is.Not.Empty.And.Not.EqualTo("untrusted server response"));
        Assert.That(navigation.Target, Is.Null);
    }

    [Test]
    public async Task Submitting_while_the_cart_request_is_in_flight_sends_only_one_request()
    {
        using var transport = new CheckoutTransport(HttpStatusCode.Created, $$"""{"id":"{{Guid.NewGuid()}}"}""")
        {
            Hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
        };
        var navigation = new CheckoutNavigation();
        using var services = MakeServices(transport, navigation);
        var page = MakeCart(services, navigation, Guid.NewGuid());

        var pending = page.Submit();
        try
        {
            await page.Submit();
            Assert.That(transport.RequestCount, Is.EqualTo(1));
        }
        finally
        {
            transport.Hold.SetResult();
            await pending;
        }
    }

    [Test]
    public async Task Expired_session_returns_to_the_cart_after_sign_in()
    {
        using var transport = new CheckoutTransport(HttpStatusCode.Unauthorized, "");
        var navigation = new CheckoutNavigation();
        using var services = MakeServices(transport, navigation);
        var page = MakeCart(services, navigation, Guid.NewGuid());

        await page.Submit();

        Assert.That(navigation.Target, Is.EqualTo("/bff/login?returnUrl=%2Fshoppingcart"));
        Assert.That(navigation.ForceLoad, Is.True);
        Assert.That(page.CartItems, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Order_client_reads_the_server_total_and_maps_missing_or_unowned_orders_to_the_same_state()
    {
        var id = Guid.NewGuid();
        using var transport = new CheckoutTransport(HttpStatusCode.OK, $$"""{"id":"{{id}}","totalPrice":12.34}""");
        using var services = MakeServices(transport, new CheckoutNavigation());
        var client = services.GetRequiredService<CheckoutClientService>();

        var response = await client.GetOrder(id);
        Assert.That(response.Value!.TotalPrice, Is.EqualTo(12.34m));
        Assert.That(transport.Path, Is.EqualTo($"/api/checkout/orders/{id}"));

        transport.Status = HttpStatusCode.NotFound;
        response = await client.GetOrder(id);

        Assert.That(response.Value, Is.Null);
        Assert.That(response.Error, Is.EqualTo(CheckoutError.NotFound));
    }

    [Test]
    public void Checkout_proxy_requires_an_authenticated_user_token_and_antiforgery()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddReverseProxy().Configure();
        using var provider = services.BuildServiceProvider();
        var routes = provider.GetRequiredService<IProxyConfigProvider>().GetConfig().Routes;
        var checkout = routes.Single(i => i.RouteId == "checkout");
        var general = routes.Single(i => i.RouteId == "api");
        var required = new RouteConfig().WithAccessToken(TokenType.User).WithAntiforgeryCheck();

        Assert.Multiple(() =>
        {
            Assert.That(checkout.Match.Path, Is.EqualTo("/api/checkout/orders/{**orderPath}"));
            Assert.That(checkout.AuthorizationPolicy, Is.EqualTo("default"));
            Assert.That(checkout.Order ?? 0, Is.LessThan(general.Order ?? 0));
            Assert.That(checkout.Metadata, Is.EquivalentTo(required.Metadata));
        });
    }

    private static TestCart MakeCart(IServiceProvider services, CheckoutNavigation navigation, Guid id)
    {
        var page = new TestCart { Checkout = services.GetRequiredService<CheckoutClientService>(), Navigation = navigation };
        page.CartItems.Add(new ShoppingCartItem { Id = id.ToString(), FullPrice = 9999m });
        return page;
    }

    private static ServiceProvider MakeServices(CheckoutTransport transport, CheckoutNavigation navigation)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<NavigationManager>(navigation);
        services.AddSingleton<IWebAssemblyHostEnvironment, SyntheticBrowser>();
        services.AddScoped<CheckoutClientService>();
        services.AddBffBlazorClient();
        services.AddRemoteApiHttpClient("backend").ConfigurePrimaryHttpMessageHandler(() => transport);
        return services.BuildServiceProvider();
    }

    private sealed class TestCart : ShoppingCart
    {
        public string? Error => CheckoutErrorMessage;
        public Task Submit() => SubmitCheckoutAsync();
    }

    private sealed class SyntheticBrowser : IWebAssemblyHostEnvironment
    {
        public string Environment => "Test";
        public string BaseAddress => "https://bff.example.invalid/";
    }

    private sealed class CheckoutNavigation : NavigationManager
    {
        public string? Target { get; private set; }
        public bool ForceLoad { get; private set; }

        public CheckoutNavigation() => Initialize("https://bff.example.invalid/", "https://bff.example.invalid/shoppingcart");

        protected override void NavigateToCore(string uri, bool forceLoad)
        {
            Target = uri;
            ForceLoad = forceLoad;
        }
    }

    private sealed class CheckoutTransport(HttpStatusCode status, string json) : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = status;
        public string? Path { get; private set; }
        public HttpMethod? Method { get; private set; }
        public string? Body { get; private set; }
        public string? Csrf { get; private set; }
        public TaskCompletionSource? Hold { get; init; }
        public int RequestCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            Path = request.RequestUri!.AbsolutePath;
            if (Hold is not null)
                await Hold.Task.WaitAsync(cancellationToken);
            Method = request.Method;
            Csrf = request.Headers.TryGetValues("X-CSRF", out var csrfValues) ? csrfValues.Single() : null;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(Status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}
