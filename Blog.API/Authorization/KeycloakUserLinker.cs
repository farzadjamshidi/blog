using System.Security.Claims;
using Blog.Application.Caching;
using Blog.Application.Identity.External;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Blog.API.Authorization;

// After a Keycloak token is validated: map its sub to our user and add IdentityId/UserProfileId claims.
public static class KeycloakUserLinker
{
    public const string Provider = "keycloak";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);
    private static readonly string[] LocalClaimTypes = { "IdentityId", "UserProfileId" };

    public static async Task OnTokenValidated(TokenValidatedContext context)
    {
        var principal = context.Principal!;
        var identity = (ClaimsIdentity)principal.Identity!;
        var sub = principal.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(sub))
        {
            context.Fail("Token has no sub claim.");
            return;
        }

        // Our claims must come only from our DB, never from the token.
        foreach (var claim in identity.Claims.Where(c => LocalClaimTypes.Contains(c.Type)).ToList())
            identity.RemoveClaim(claim);

        var services = context.HttpContext.RequestServices;
        var cache = services.GetRequiredService<ICacheService>();
        var ct = context.HttpContext.RequestAborted;
        var cacheKey = $"external-user:{Provider}:{sub}";

        var user = await cache.GetAsync<LinkedUser>(cacheKey, ct);
        if (user == null)
        {
            var result = await services.GetRequiredService<IExternalUserProvisioner>().ProvisionAsync(
                new ExternalIdentity(
                    Provider,
                    sub,
                    principal.FindFirst("email")?.Value,
                    principal.FindFirst("email_verified")?.Value == "true",
                    principal.FindFirst("given_name")?.Value,
                    principal.FindFirst("family_name")?.Value),
                ct);

            if (result.User == null)
            {
                context.Fail(result.Error ?? "User could not be provisioned.");
                return;
            }

            user = result.User;
            await cache.SetAsync(cacheKey, user, CacheDuration, ct);
        }

        identity.AddClaim(new Claim("IdentityId", user.IdentityId));
        identity.AddClaim(new Claim("UserProfileId", user.UserProfileId.ToString()));
    }
}
