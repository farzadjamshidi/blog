namespace Blog.Application.Post;

// Single source of truth for "who may change this post". Used both to
// enforce (Update/Delete handlers throw ForbiddenAccessException) and to
// advertise (the CanDelete flag on GET post, so the UI can hide actions
// it would be refused). Keeping one rule means the UI can never drift
// from what the API actually enforces. Step 2 (permissions) extends this
// to "author OR has posts.moderate" here, with no UI change needed.
public static class PostAuthorization
{
    public static bool CanModify(Guid postAuthorId, Guid userProfileId)
        => postAuthorId == userProfileId;
}
