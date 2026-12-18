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

    Task<bool> CanDeleteCommentAsync(Guid commentAuthorId, Guid postAuthorId, CancellationToken cancellationToken = default);

    bool CanRemoveInteraction(Guid ownerId);
}

public class PostAuthorization : IPostAuthorization
{
    private readonly ICurrentUser _currentUser;
    private readonly IPermissionService _permissionService;
    private IReadOnlySet<string>? _permissions; // per request (scoped service)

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

        return await HasPermissionAsync(Permissions.PostsModerate, cancellationToken);
    }

    // The comment's author, OR the author of the post it's on (they
    // moderate their own post's discussion), OR anyone with comments.delete.
    public async Task<bool> CanDeleteCommentAsync(Guid commentAuthorId, Guid postAuthorId, CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return false;
        }

        if (_currentUser.UserProfileId == commentAuthorId || _currentUser.UserProfileId == postAuthorId)
        {
            return true;
        }

        return await HasPermissionAsync(Permissions.CommentsDelete, cancellationToken);
    }

    // The reaction's owner only: no exception for moderators or the post's author.
    public bool CanRemoveInteraction(Guid ownerId)
        => _currentUser.IsAuthenticated && _currentUser.UserProfileId == ownerId;

    private async Task<bool> HasPermissionAsync(string permission, CancellationToken cancellationToken)
    {
        if (_currentUser.IdentityId is null)
        {
            return false;
        }

        _permissions ??= await _permissionService.GetPermissionsAsync(_currentUser.IdentityId, cancellationToken);
        return _permissions.Contains(permission);
    }
}
