using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Edu_Infinite.Api.Services;

internal static class LearnerSubject
{
   // Call only with the principal supplied by successful API bearer authentication.
   internal static string? Resolve(ClaimsPrincipal? principal)
   {
      if (principal?.Identities.ToArray() is not [var identity] || !identity.IsAuthenticated)
         return null;

      var subjects = identity.Claims.Where(claim =>
         claim.Type == ClaimTypes.NameIdentifier || claim.Type == "sub").ToArray();
      if (subjects is not [var subject] || subject.Type != ClaimTypes.NameIdentifier ||
          !subject.Properties.TryGetValue(JsonWebTokenHandler.ShortClaimTypeProperty, out var originalType) ||
          originalType != "sub")
         return null;

      var id = subject.Value;
      return string.IsNullOrWhiteSpace(id) || id.Length > 450 || id.EndsWith(' ') ? null : id;
   }
}
