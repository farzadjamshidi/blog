using Blog.API.Authorization;
using Blog.Application.Authorization;
using Blog.Application.Identity.External;
using Blog.Application.Post;
using Microsoft.AspNetCore.Authentication.JwtBearer;
namespace Blog.API.Registrars;

public class IdentityRegistrar: IWebApplicationBuilderRegistrar
{
    public void RegisterServices(WebApplicationBuilder builder)
    {
        // Scoped: depends on the scoped DataContext.
        builder.Services.AddScoped<IPermissionService, PermissionService>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
        builder.Services.AddScoped<IPostAuthorization, PostAuthorization>();
        builder.Services.AddScoped<IExternalUserProvisioner, ExternalUserProvisioner>();
        var keycloak = builder.Configuration.GetSection("Keycloak").Get<KeycloakSettings>()
            ?? throw new InvalidOperationException("Missing 'Keycloak' configuration section.");

        // Only Keycloak tokens (learning-notes 53, K7): the old symmetric-key scheme is gone.
        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwt =>
            {
                jwt.Authority = keycloak.Authority;
                jwt.Audience = keycloak.Audience;
                if (!string.IsNullOrEmpty(keycloak.MetadataAddress))
                {
                    jwt.MetadataAddress = keycloak.MetadataAddress;
                }
                jwt.RequireHttpsMetadata = keycloak.RequireHttpsMetadata;
                // Keep claim names as issued (sub, email), not long .NET URIs.
                jwt.MapInboundClaims = false;
                jwt.Events = new JwtBearerEvents { OnTokenValidated = KeycloakUserLinker.OnTokenValidated };
            });
    }
}
