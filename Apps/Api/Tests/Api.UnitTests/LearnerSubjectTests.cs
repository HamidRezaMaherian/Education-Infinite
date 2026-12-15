using System.Security.Claims;
using System.Security.Cryptography;
using Edu_Infinite.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NUnit.Framework;

namespace Api.UnitTests;

public class LearnerSubjectTests
{
   [Test]
   public async Task Validated_bearer_subject_maps_to_the_exact_identity_user_id()
   {
      const string subject = "Synthetic-User-41";
      var options = new JwtBearerOptions { MapInboundClaims = true };
      var handler = options.TokenHandlers.OfType<JsonWebTokenHandler>().Single();
      var key = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
      var token = handler.CreateToken(new SecurityTokenDescriptor
      {
         Issuer = "synthetic-identity", Audience = "synthetic-api",
         Claims = new Dictionary<string, object> { ["sub"] = subject },
         SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
      });
      var result = await handler.ValidateTokenAsync(token, new TokenValidationParameters
      {
         ValidIssuer = "synthetic-identity", ValidAudience = "synthetic-api", IssuerSigningKey = key
      });
      Assert.That(result.IsValid, Is.True);
      Assert.That(LearnerSubject.Resolve(new ClaimsPrincipal(result.ClaimsIdentity)), Is.EqualTo(subject));
   }

   [TestCase("")]
   [TestCase(" ")]
   [TestCase("subject ")]
   public void Invalid_subject_denies(string value) =>
      Assert.That(LearnerSubject.Resolve(new ClaimsPrincipal(Identity(value))), Is.Null);

   [Test]
   public void Anonymous_missing_or_unmapped_identity_denies()
   {
      var anonymous = new ClaimsIdentity(Identity("alice").Claims);
      var namesOnly = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Email, "synthetic@example.invalid"),
         new Claim(ClaimTypes.Name, "alice"), new Claim("sub", "alice") }, "test");
      Assert.That(LearnerSubject.Resolve(null), Is.Null);
      Assert.That(LearnerSubject.Resolve(new ClaimsPrincipal(anonymous)), Is.Null);
      Assert.That(LearnerSubject.Resolve(new ClaimsPrincipal(namesOnly)), Is.Null);
      Assert.That(LearnerSubject.Resolve(new ClaimsPrincipal(Identity(new string('x', 451)))), Is.Null);
   }

   [Test]
   public void Ambiguous_subject_or_identity_denies()
   {
      var identity = Identity("alice");
      identity.AddClaims(Identity("bob").Claims);
      Assert.That(LearnerSubject.Resolve(new ClaimsPrincipal(identity)), Is.Null);
      Assert.That(LearnerSubject.Resolve(new ClaimsPrincipal(new[] { Identity("alice"), Identity("bob") })), Is.Null);
      var mixed = Identity("alice");
      mixed.AddClaim(new Claim("sub", "bob"));
      Assert.That(LearnerSubject.Resolve(new ClaimsPrincipal(mixed)), Is.Null);
   }

   [Test]
   public void Another_claim_mapped_to_name_identifier_denies()
   {
      var identity = Identity("alice");
      identity.Claims.Single().Properties[JsonWebTokenHandler.ShortClaimTypeProperty] = "nameid";
      Assert.That(LearnerSubject.Resolve(new ClaimsPrincipal(identity)), Is.Null);
   }

   private static ClaimsIdentity Identity(string value)
   {
      var claim = new Claim(ClaimTypes.NameIdentifier, value);
      claim.Properties[JsonWebTokenHandler.ShortClaimTypeProperty] = "sub";
      return new ClaimsIdentity(new[] { claim }, "test");
   }
}
