namespace Blog.Domain.Authorization;

// The permission catalog. Code always checks permissions (never role
// names); roles are only bundles of these, stored as Identity RoleClaims
// with ClaimType = Permissions.ClaimType. "Own vs. any" is not encoded
// here: e.g. posts.edit means "may edit posts", and the ABAC rule in
// PostAuthorization narrows that to the author (or a moderator).
public static class Permissions
{
    public const string ClaimType = "permission";

    public const string PostsCreate = "posts.create";
    public const string PostsEdit = "posts.edit";
    public const string PostsDelete = "posts.delete";
    public const string PostsModerate = "posts.moderate";
    public const string CommentsDelete = "comments.delete";
}
