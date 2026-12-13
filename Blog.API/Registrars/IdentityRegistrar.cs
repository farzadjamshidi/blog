using System.Text;
using Blog.API.Authorization;
using Blog.Application.Authorization;
using Blog.Application.Identity.External;
using Blog.Application.Identity.Services;
using Blog.Application.Post;
using Blog.Application.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
namespace Blog.API.Registrars;

public class IdentityRegistrar: IWebApplicationBuilderRegistrar
{
    public void RegisterServices(WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<IdentityService>();
        // Scoped: depends on the scoped DataContext.
        builder.Services.AddScoped<IPermissionService, PermissionService>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
        builder.Services.AddScoped<IPostAuthorization, PostAuthorization>();
        builder.Services.AddScoped<IExternalUserProvisioner, ExternalUserProvisioner>();
        var keycloak = builder.Configuration.GetSection("Keycloak").Get<KeycloakSettings>()
            ?? throw new InvalidOperationException("Missing 'Keycloak' configuration section.");

        var jwtSettings = new JwtSettings();
        builder.Configuration.Bind(nameof(JwtSettings), jwtSettings);

        var jwtSection = builder.Configuration.GetSection(nameof(JwtSettings));
        builder.Services.Configure<JwtSettings>(jwtSection);
        builder.Services
            .AddAuthentication(a
                =>
            {
                a.DefaultAuthenticateScheme = AuthSchemes.Bearer;
                a.DefaultScheme = AuthSchemes.Bearer;
                a.DefaultChallengeScheme = AuthSchemes.Bearer;
            })
            .AddPolicyScheme(AuthSchemes.Bearer, "Local or Keycloak, by issuer", options =>
            {
                options.ForwardDefaultSelector = context => AuthSchemes.Select(context, keycloak.Authority);
            })
            .AddJwtBearer(AuthSchemes.Keycloak, jwt =>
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
            })
            .AddJwtBearer(AuthSchemes.Local, jwt =>
            {
                jwt.SaveToken = true;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(jwtSettings.SigningKey
                        ?? throw new InvalidOperationException())),
                    ValidateIssuer = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidateAudience = true,
                    ValidAudiences = jwtSettings.Audiences,
                    RequireExpirationTime = false,
                    ValidateLifetime = true
                };
                jwt.Audience = jwtSettings.Audiences?[0];
                jwt.ClaimsIssuer = jwtSettings.Issuer;
                jwt.Events = new JwtBearerEvents
                {
                    // Browsers can't set an Authorization header on a WebSocket
                    // handshake, so the SignalR client sends the token as an
                    // access_token query parameter instead — only for the hub's
                    // own path, every other endpoint still uses the header.
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(accessToken) &&
                            context.HttpContext.Request.Path.StartsWithSegments("/notification"))
                        {
                            context.Token = accessToken;
                        }
                        return Task.CompletedTask;
                    }
                };
            });
    }
}