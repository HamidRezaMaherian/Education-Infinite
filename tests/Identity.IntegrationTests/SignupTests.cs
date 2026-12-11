using Duende.IdentityServer.Models;
using Duende.IdentityServer.Services;
using Duende.IdentityServer.Stores;
using Edu_Infinite.Identity.API.Models;
using Edu_Infinite.Identity.API.Pages.Account.Signup;
using IdentityServerAspNetIdentity.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace Identity.IntegrationTests;

public class SignupTests
{
    private const string ValidSyntheticPassword = "Example-Only7!";
    private const string AvatarUrl = "https://example.invalid/student.png";

    public enum FormCase { Valid, MissingUsername, ShortPassword }

    [TestCase(FormCase.Valid)]
    [TestCase(FormCase.MissingUsername)]
    [TestCase(FormCase.ShortPassword)]
    public async Task Signup_handles_ordinary_form_submissions(FormCase form)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<IdentityAppDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>().AddEntityFrameworkStores<IdentityAppDbContext>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<IdentityAppDbContext>();
        await db.Database.EnsureCreatedAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<IdentityOptions>>();
        var schemes = new Mock<IAuthenticationSchemeProvider>();
        schemes.Setup(s => s.GetAllSchemesAsync()).ReturnsAsync(Array.Empty<AuthenticationScheme>());
        var identityProviders = new Mock<IIdentityProviderStore>();
        identityProviders.Setup(s => s.GetAllSchemeNamesAsync()).ReturnsAsync(Array.Empty<IdentityProviderName>());
        var interaction = new Mock<IIdentityServerInteractionService>();
        interaction.Setup(s => s.GetAuthorizationContextAsync(null)).ReturnsAsync((AuthorizationRequest?)null);
        var signIn = new Mock<SignInManager<ApplicationUser>>(users,
            new HttpContextAccessor(), scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>(),
            options, NullLogger<SignInManager<ApplicationUser>>.Instance, schemes.Object,
            new DefaultUserConfirmation<ApplicationUser>());
        signIn.Setup(s => s.SignInAsync(It.IsAny<ApplicationUser>(), false, null)).Returns(Task.CompletedTask);

        var url = new Mock<IUrlHelper>(MockBehavior.Strict);
        url.Setup(u => u.IsLocalUrl(null)).Returns(false);
        var inputPassword = form == FormCase.ShortPassword ? "Aa1!" : ValidSyntheticPassword;
        var page = new IndexModel(interaction.Object, schemes.Object, identityProviders.Object,
            Mock.Of<IEventService>(), users, signIn.Object)
        {
            PageContext = new PageContext(),
            Url = url.Object,
            Input = new IndexModel.InputModel
            {
                Username = form == FormCase.MissingUsername ? "" : "synthetic-student",
                Email = "student@example.invalid",
                AvatarUrl = AvatarUrl,
                Password = inputPassword,
                ConfirmPassword = inputPassword
            }
        };

        // A direct handler call starts after MVC model binding/validation.
        if (form == FormCase.MissingUsername)
            page.ModelState.AddModelError("Input.Username", "The Username field is required.");

        var result = await page.OnPostAsync();
        var saved = await db.Users.AsNoTracking().ToListAsync();

        if (form == FormCase.Valid)
        {
            Assert.That(result, Is.TypeOf<RedirectResult>());
            Assert.That(((RedirectResult)result).Url, Is.EqualTo("~/"));
            Assert.That(saved, Has.Count.EqualTo(1));
            var student = saved.Single();
            Assert.Multiple(() =>
            {
                Assert.That(student.UserName, Is.EqualTo("synthetic-student"));
                Assert.That(student.Email, Is.EqualTo("student@example.invalid"));
                Assert.That(student.Avatar.ToString(), Is.EqualTo(AvatarUrl));
            });
            Assert.That(await users.CheckPasswordAsync(student, inputPassword), Is.True);
            signIn.Verify(s => s.SignInAsync(It.Is<ApplicationUser>(u => u.Id == student.Id), false, null), Times.Once);
            return;
        }

        Assert.That(result, Is.TypeOf<PageResult>());
        Assert.That(saved, Is.Empty);
        if (form == FormCase.MissingUsername)
            Assert.That(page.ModelState["Input.Username"]!.Errors, Has.Count.EqualTo(1));
        else
            Assert.That(page.ModelState[string.Empty]!.Errors.Select(e => e.ErrorMessage),
                Does.Contain(new IdentityErrorDescriber().PasswordTooShort(options.Value.Password.RequiredLength).Description));

        signIn.Verify(s => s.SignInAsync(It.IsAny<ApplicationUser>(), It.IsAny<bool>(), It.IsAny<string>()), Times.Never);
    }
}
