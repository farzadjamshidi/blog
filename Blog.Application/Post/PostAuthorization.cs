using Blog.Application.Authorization;
using Blog.Domain.Authorization;

namespace Blog.Application.Post;

// Single source of truth for "may the current user change this post?"
// (resource-based / ABAC). Used both to enforce (Update/Delete handlers
// throw ForbiddenAccessException) and to advertise (the CanDelete flag on
// GET post, so the UI shows exactly the actions the API will accept).
public interface IPostAuthorization
{
    Task<bool> CanModifyPostAsync(Guid postAuthorId, CancellationToken cancellationToken = default);
}

public class PostAuthorization : IPostAuthorization
{
    private readonly ICurrentUser _currentUser;
    private readonly IPermissionService _permissionService;

    public PostAuthorization(ICurrentUser currentUser, IPermissionService permissionService)
    {
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    // The author, OR anyone with posts.moderate.
    public async Task<bool> CanModifyPostAsync(Guid postAuthorId, CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return false;
        }

        // Ownership first: it needs no lookup.
        if (_currentUser.UserProfileId == postAuthorId)
        {
            return true;
        }

        return _currentUser.IdentityId is not null
               && await _permissionService.HasPermissionAsync(
                   _currentUser.IdentityId, Permissions.PostsModerate, cancellationToken);
    }
}
