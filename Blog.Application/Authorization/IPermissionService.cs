namespace Blog.Application.Authorization;

// "What may this user do?" — the union of the permissions of all the
// user's roles (Identity UserRoles + RoleClaims). Keyed by the Identity
// user id (the "IdentityId" JWT claim), since that's what UserRoles
// stores.
public interface IPermissionService
{
    Task<IReadOnlySet<string>> GetPermissionsAsync(string identityId, CancellationToken cancellationToken = default);

    Task<bool> HasPermissionAsync(string identityId, string permission, CancellationToken cancellationToken = default);

    // Call after changing a user's roles, so the change applies on their
    // next request instead of when the cache entry expires.
    Task InvalidateAsync(string identityId, CancellationToken cancellationToken = default);
}
