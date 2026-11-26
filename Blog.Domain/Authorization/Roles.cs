namespace Blog.Domain.Authorization;

// Seeded roles. Ids are fixed (not generated) so migrations, the
// backfill SQL and registration all refer to the same rows. A user's
// permissions are the union of all their roles' permissions, so a
// moderator is normally also an Author.
public static class Roles
{
    public const string Author = "Author";
    public const string AuthorId = "8f1c2a4e-3b6d-4e7f-9a10-1b2c3d4e5f60";

    public const string Moderator = "Moderator";
    public const string ModeratorId = "2d7e9b1a-6c4f-4a3e-8b2d-0f1e2d3c4b5a";
}
