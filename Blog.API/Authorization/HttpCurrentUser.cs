using Blog.Application.Authorization;

namespace Blog.API.Authorization;

// ICurrentUser backed by the current request's validated JWT. Same claim
// names as HttpContextExtensions, but tolerant: a missing or malformed
// claim yields null instead of throwing, since ICurrentUser is also asked
// about anonymous requests.
public class HttpCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpCurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public bool IsAuthenticated
        => _httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public string? IdentityId
        => IsAuthenticated ? FindClaim("IdentityId") : null;

    public Guid? UserProfileId
        => IsAuthenticated && Guid.TryParse(FindClaim("UserProfileId"), out var id) ? id : null;

    private string? FindClaim(string type)
    {
        var value = _httpContextAccessor.HttpContext?.User.FindFirst(type)?.Value?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
