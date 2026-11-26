using Blog.Application.Caching;
using Blog.DAL;
using Blog.Domain.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Blog.Application.Authorization;

// Looked up from the DB (not baked into the JWT) so role changes take
// effect without the user having to log in again, and cached through
// ICacheService (Redis in Docker, in-memory otherwise) because this runs
// on every permission-checked request.
public class PermissionService : IPermissionService
{
    // Bounds staleness when roles are changed outside the app (e.g. by
    // hand in SQL). Changes made through the app should call
    // InvalidateAsync instead of waiting this out.
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    private readonly DataContext _ctx;
    private readonly ICacheService _cacheService;

    public PermissionService(DataContext ctx, ICacheService cacheService)
    {
        _ctx = ctx;
        _cacheService = cacheService;
    }

    private static string CacheKey(string identityId) => $"permissions:{identityId}";

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(string identityId, CancellationToken cancellationToken = default)
    {
        var cached = await _cacheService.GetAsync<string[]>(CacheKey(identityId), cancellationToken);
        if (cached != null)
        {
            return cached.ToHashSet();
        }

        // One query: the user's roles joined to those roles' permission
        // claims. Distinct because two roles may grant the same permission.
        var permissions = await (
                from userRole in _ctx.UserRoles
                join roleClaim in _ctx.RoleClaims on userRole.RoleId equals roleClaim.RoleId
                where userRole.UserId == identityId
                      && roleClaim.ClaimType == Permissions.ClaimType
                      && roleClaim.ClaimValue != null
                select roleClaim.ClaimValue!)
            .Distinct()
            .ToArrayAsync(cancellationToken);

        // Cached even when empty: a user with no roles is a valid answer,
        // and not caching it would hit the DB on every one of their requests.
        await _cacheService.SetAsync(CacheKey(identityId), permissions, CacheDuration, cancellationToken);

        return permissions.ToHashSet();
    }

    public async Task<bool> HasPermissionAsync(string identityId, string permission, CancellationToken cancellationToken = default)
    {
        var permissions = await GetPermissionsAsync(identityId, cancellationToken);
        return permissions.Contains(permission);
    }

    public Task InvalidateAsync(string identityId, CancellationToken cancellationToken = default)
        => _cacheService.RemoveAsync(CacheKey(identityId), cancellationToken);
}
