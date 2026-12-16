using Blazored.LocalStorage;
using Blazorise;
using Blazorise.Bootstrap;
using Blazorise.Icons.FontAwesome;
using Duende.Bff.Blazor.Client;
using Edu_Infinite.Apps.Web.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace Edu_Infinite.Apps.Web
{
   public static class Program
   {
      public static async Task Main(string[] args)
      {
         var builder = WebAssemblyHostBuilder.CreateDefault(args);
         builder.RootComponents.Add<App>("#app");
         builder.Services.ConfigureWebAppServices();
         builder.Services
             .AddBffBlazorClient(cfg =>
             {
                cfg.WebAssemblyStateProviderPollingInterval = int.MaxValue; // Provides auth state provider that polls the /bff/user endpoint
             })
             .AddCascadingAuthenticationState();
         builder.Services.AddRemoteApiHttpClient("backend");

         await builder.Build().RunAsync();
      }
      public static void ConfigureWebAppServices(this IServiceCollection services)
      {
         services.AddTransient<AntiforgeryHandler>();

         services.AddHttpClient("identity", client => client.BaseAddress = new Uri("https://localhost:44333"))
                .AddHttpMessageHandler<AntiforgeryHandler>();

         services.AddSingleton<CourseClientService>();
         services.AddSingleton<IdentityClientService>();
         services.AddScoped<ShoppingCartService>();
         services.AddScoped<CheckoutClientService>();
         services.AddBlazoredLocalStorage();
         services
          .AddBlazorise(options =>
          {
             options.Immediate = true;
          })
          .AddBootstrapProviders()
          .AddFontAwesomeIcons();
      }
   }
   file class Dummy { }
}
