using Microsoft.IdentityModel.JsonWebTokens;

namespace Blog.API.Authorization;

public static class AuthSchemes
{
    // Policy scheme: forwards to Local or Keycloak by the token's issuer.
    public const string Bearer = "Bearer";
    // Old tokens issued by Blog.API itself (symmetric key). Removed in K7.
    public const string Local = "Local";
    public const string Keycloak = "Keycloak";

    // Reads iss WITHOUT validating; the chosen scheme does the real validation.
    public static string Select(HttpContext context, string keycloakIssuer)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Local;
        }

        try
        {
            var issuer = new JsonWebToken(header["Bearer ".Length..].Trim()).Issuer;
            return string.Equals(issuer, keycloakIssuer, StringComparison.Ordinal) ? Keycloak : Local;
        }
        catch (ArgumentException)
        {
            return Local; // not a JWT at all; Local rejects it
        }
    }
}

public class KeycloakSettings
{
    // The realm URL; must equal the tokens' iss.
    public string Authority { get; set; } = "";
    public string Audience { get; set; } = "";
    // Optional: where to fetch discovery from if not Authority (Docker: keycloak:8080).
    public string? MetadataAddress { get; set; }
    public bool RequireHttpsMetadata { get; set; } = true;
}
