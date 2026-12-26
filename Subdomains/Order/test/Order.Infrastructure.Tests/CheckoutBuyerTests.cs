using System.Security.Claims;
using Edu_Infinite.Order.Infrastructure.Commands;
using Microsoft.AspNetCore.Http;
using NUnit.Framework;

namespace Order.Infrastructure.Tests;

public class CheckoutBuyerTests
{
    [Test]
    public void Buyer_comes_from_the_current_request()
    {
        var context = new HttpContextAccessor();
        Assert.Throws<UnauthorizedAccessException>(() => CheckoutBuyer.GetRequired(context));
    }

    [Test]
    public void Buyer_does_not_combine_claims_from_different_identities()
    {
        var request = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new[]
            {
                new ClaimsIdentity(new[] { new Claim("iss", "https://identity.example.invalid") }, "synthetic"),
                new ClaimsIdentity(new[] { new Claim("sub", "unrelated-subject") })
            })
        };
        var context = new HttpContextAccessor { HttpContext = request };

        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => CheckoutBuyer.GetRequired(context));
        }
        finally
        {
            context.HttpContext = null;
        }
    }
}
