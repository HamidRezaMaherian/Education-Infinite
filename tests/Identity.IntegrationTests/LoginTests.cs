using System.Security.Claims;
using Duende.IdentityServer.Events;
using Duende.IdentityServer.Models;
using Duende.IdentityServer.Services;
using Duende.IdentityServer.Stores;
using Edu_Infinite.Identity.API.Models;
using Edu_Infinite.SharedKernel.ValueObjects;
using IdentityServerAspNetIdentity.Data;
using IdentityServerAspNetIdentity.Pages.Login;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;

namespace Identity.IntegrationTests;

public class LoginTests
{
    private const string Username = "synthetic-learner";
    private const string ValidSyntheticPassword = "Example-Only7!";

    public enum FormCase { Valid, RejectedPassword, MissingPassword }

    [TestCase(FormCase.Valid)]
    [TestCase(FormCase.RejectedPassword)]
    [TestCase(FormCase.MissingPassword)]
    public async Task Login_handles_ordinary_form_submissions(FormCase form)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var authentication = new Mock<IAuthenticationService>();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddAuthentication();
        services.AddSingleton(authentication.Object);
        services.AddDbContext<IdentityAppDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>()
            .AddEntityFrameworkStores<IdentityAppDbContext>()
            .AddSignInManager();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityAppDbContext>();
        await db.Database.EnsureCreatedAsync();

        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = Username,
            Email = "learner@example.invalid",
            Avatar = new Blob("https://example.invalid/learner.png")
        };
        Assert.That((await users.CreateAsync(user, ValidSyntheticPassword)).Succeeded, Is.True);
        db.ChangeTracker.Clear();

        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        signIn.Context = httpContext;
        var schemes = scope.ServiceProvider.GetRequiredService<IAuthenticationSchemeProvider>();
        var identityProviders = new Mock<IIdentityProviderStore>();
        identityProviders.Setup(s => s.GetAllSchemeNamesAsync()).ReturnsAsync(Array.Empty<IdentityProviderName>());
        var interaction = new Mock<IIdentityServerInteractionService>();
        interaction.Setup(s => s.GetAuthorizationContextAsync(null)).ReturnsAsync((AuthorizationRequest?)null);
        var events = new Mock<IEventService>();
        var url = new Mock<IUrlHelper>();
        url.Setup(u => u.IsLocalUrl(null)).Returns(false);
        var page = new IdentityServerAspNetIdentity.Pages.Login.Index(interaction.Object, schemes, identityProviders.Object, events.Object, users, signIn)
        {
            PageContext = new PageContext { HttpContext = httpContext },
            Url = url.Object,
            Input = new InputModel
            {
                Username = Username,
                Password = form switch
                {
                    FormCase.Valid => ValidSyntheticPassword,
                    FormCase.RejectedPassword => "Other-Example8!",
                    _ => ""
                },
                Button = "login"
            }
        };

        // Direct handler tests receive the validation state that MVC would populate.
        if (form == FormCase.MissingPassword)
            page.ModelState.AddModelError("Input.Password", "The Password field is required.");

        var result = await page.OnPost();

        if (form == FormCase.Valid)
        {
            Assert.That(result, Is.TypeOf<RedirectResult>());
            Assert.That(((RedirectResult)result).Url, Is.EqualTo("~/"));
            authentication.Verify(a => a.SignInAsync(httpContext, IdentityConstants.ApplicationScheme,
                It.Is<ClaimsPrincipal>(p => p.FindFirstValue(ClaimTypes.NameIdentifier) == user.Id),
                It.Is<AuthenticationProperties>(p => !p.IsPersistent)), Times.Once);
            events.Verify(e => e.RaiseAsync(It.IsAny<UserLoginSuccessEvent>()), Times.Once);
            return;
        }

        Assert.That(result, Is.TypeOf<PageResult>());
        Assert.That(page.View.EnableLocalLogin, Is.True);
        var errorKey = form == FormCase.MissingPassword ? "Input.Password" : string.Empty;
        Assert.That(page.ModelState[errorKey]!.Errors, Is.Not.Empty);
        authentication.Verify(a => a.SignInAsync(It.IsAny<HttpContext>(), It.IsAny<string>(),
            It.IsAny<ClaimsPrincipal>(), It.IsAny<AuthenticationProperties>()), Times.Never);
        events.Verify(e => e.RaiseAsync(It.IsAny<UserLoginSuccessEvent>()), Times.Never);
    }
}
