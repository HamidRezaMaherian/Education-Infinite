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
using Microsoft.JSInterop;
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
            Assert.That(json.RootElement.EnumerateObject().Select(i => i.Name), Is.EquivalentTo(new[] { "requestId", "courseIds" }));
            Assert.That(json.RootElement.GetProperty("requestId").GetGuid(), Is.Not.EqualTo(Guid.Empty));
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

    [Test]
    public async Task The_browser_reuses_the_attempt_after_a_lost_response_and_releases_it_after_success()
    {
        var browser = new CheckoutSession();
        var courseId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        using var transport = new CheckoutTransport(HttpStatusCode.OK, $$"""{"id":"{{orderId}}"}""") { LoseResponse = true };
        var navigation = new CheckoutNavigation();
        using var services = MakeServices(transport, navigation, browser);
        var page = MakeCart(services, navigation, courseId);
        await page.Submit();
        var firstKey = ReadRequestId(transport);

        using var nextPageServices = MakeServices(transport, navigation, browser);
        var reloaded = MakeCart(nextPageServices, navigation, courseId);
        transport.LoseResponse = false;
        await reloaded.Submit();
        Assert.That(ReadRequestId(transport), Is.EqualTo(firstKey));

        await MakeCart(nextPageServices, navigation, courseId).Submit();
        Assert.That(ReadRequestId(transport), Is.Not.EqualTo(firstKey));
    }

    [Test]
    public async Task Changing_the_cart_starts_a_new_attempt_and_a_conflict_preserves_the_cart()
    {
        using var transport = new CheckoutTransport(HttpStatusCode.ServiceUnavailable, "");
        var navigation = new CheckoutNavigation();
        using var services = MakeServices(transport, navigation);
        var first = MakeCart(services, navigation, Guid.NewGuid());
        await first.Submit();
        var firstKey = ReadRequestId(transport);

        var changed = MakeCart(services, navigation, Guid.NewGuid());
        transport.Status = HttpStatusCode.Conflict;
        await changed.Submit();
        var conflictingKey = ReadRequestId(transport);
        Assert.That(conflictingKey, Is.Not.EqualTo(firstKey));
        Assert.That(changed.CartItems, Has.Count.EqualTo(1));
        Assert.That(changed.Error, Is.Not.Empty);
        Assert.That(navigation.Target, Is.Null);

        await changed.Submit();
        Assert.That(ReadRequestId(transport), Is.Not.EqualTo(conflictingKey));
    }

    private static Guid ReadRequestId(CheckoutTransport transport)
    {
        using var body = JsonDocument.Parse(transport.Body!);
        return body.RootElement.GetProperty("requestId").GetGuid();
    }

    private static ServiceProvider MakeServices(CheckoutTransport transport, CheckoutNavigation navigation, CheckoutSession? browser = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<NavigationManager>(navigation);
        services.AddSingleton<IWebAssemblyHostEnvironment, SyntheticBrowser>();
        services.AddSingleton<IJSRuntime>(browser ?? new CheckoutSession());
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

    private sealed class CheckoutSession : IJSRuntime
    {
        private string? _attempt;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, default, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            switch (identifier)
            {
                case "sessionStorage.getItem":
                    return ValueTask.FromResult((TValue)(object?)_attempt!);
                case "sessionStorage.setItem":
                    _attempt = (string?)args![1];
                    break;
                case "sessionStorage.removeItem":
                    _attempt = null;
                    break;
                default:
                    throw new InvalidOperationException(identifier);
            }
            return ValueTask.FromResult(default(TValue)!);
        }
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
        public bool LoseResponse { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            Path = request.RequestUri!.AbsolutePath;
            if (Hold is not null)
                await Hold.Task.WaitAsync(cancellationToken);
            Method = request.Method;
            Csrf = request.Headers.TryGetValues("X-CSRF", out var csrfValues) ? csrfValues.Single() : null;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            if (LoseResponse)
                throw new HttpRequestException("Synthetic response loss.");

            return new HttpResponseMessage(Status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}
