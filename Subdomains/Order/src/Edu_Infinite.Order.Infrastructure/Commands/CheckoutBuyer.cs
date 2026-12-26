using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Edu_Infinite.Order.Infrastructure.Commands
{
   internal sealed record CheckoutBuyer(string UserName, string Key)
   {
      public static CheckoutBuyer GetRequired(IHttpContextAccessor context)
      {
         if (context.HttpContext?.User.Identity is not ClaimsIdentity { IsAuthenticated: true } identity)
            throw new UnauthorizedAccessException("An authenticated buyer is required.");

         var issuer = identity.FindFirst("iss")?.Value;
         var subject = identity.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? identity.FindFirst("sub")?.Value;
         if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(subject))
            throw new UnauthorizedAccessException("The buyer identity requires an issuer and subject.");

         // A canonical hex key preserves case-sensitive identity even on a case-insensitive database.
         var key = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new[] { issuer, subject })));
         var userName = string.IsNullOrWhiteSpace(identity.Name) ? subject : identity.Name;
         return new CheckoutBuyer(userName, key);
      }
   }
}
