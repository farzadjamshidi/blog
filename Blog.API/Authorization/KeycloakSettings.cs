namespace Blog.API.Authorization;

public class KeycloakSettings
{
    // The realm URL; must equal the tokens' iss.
    public string Authority { get; set; } = "";
    public string Audience { get; set; } = "";
    // Optional: where to fetch discovery from if not Authority (Docker: keycloak:8080).
    public string? MetadataAddress { get; set; }
    public bool RequireHttpsMetadata { get; set; } = true;
}
