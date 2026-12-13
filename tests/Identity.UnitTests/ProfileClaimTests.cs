using System.Security.Claims;
using Duende.IdentityServer.Models;
using Edu_Infinite.Identity.API.Models;
using IdentityServerAspNetIdentity;
using Microsoft.AspNetCore.Identity;
using Moq;
using NUnit.Framework;

namespace Identity.UnitTests;

public class ProfileClaimTests
{
    [Test]
    public async Task Profile_issues_only_requested_claims_and_preserves_multiple_values()
    {
        var claims = await GetIssuedClaims("name", "role", "unknown");

        Assert.That(claims, Is.EquivalentTo(new[]
        {
            ("name", "Example Instructor"),
            ("role", "instructor"),
            ("role", "reviewer")
        }));
    }

    [Test]
    public async Task Profile_issues_no_claims_when_none_are_requested()
    {
        Assert.That(await GetIssuedClaims(), Is.Empty);
    }

    private static async Task<(string Type, string Value)[]> GetIssuedClaims(params string[] requested)
    {
        var user = new ApplicationUser { Id = "synthetic-id" };
        var store = Mock.Of<IUserStore<ApplicationUser>>();
        using var manager = new Mock<UserManager<ApplicationUser>>(
            store, null, null, null, null, null, null, null, null).Object;
        Mock.Get(manager).Setup(m => m.FindByIdAsync(user.Id)).ReturnsAsync(user);

        var factory = new Mock<IUserClaimsPrincipalFactory<ApplicationUser>>(MockBehavior.Strict);
        factory.Setup(f => f.CreateAsync(user)).ReturnsAsync(new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("name", "Example Instructor"),
            new Claim("role", "instructor"),
            new Claim("role", "reviewer"),
            new Claim("email", "instructor@example.invalid")
        })));

        var subject = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", user.Id) }, "synthetic"));
        var context = new ProfileDataRequestContext(subject, new Client(), "UserInfoEndpoint", requested);
        await new CustomProfileService(manager, factory.Object).GetProfileDataAsync(context);
        return context.IssuedClaims.Select(c => (c.Type, c.Value)).ToArray();
    }
}
