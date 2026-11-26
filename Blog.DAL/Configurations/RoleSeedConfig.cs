using Blog.Domain.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Blog.DAL.Configurations;

// Reference data owned by the schema: seeded through migrations
// (HasData), so every database that runs `dotnet ef database update`
// gets the same roles and permissions. All values are constants:
// a generated Guid or ConcurrencyStamp would make EF think the seed
// changed and emit a new migration every time.
internal class IdentityRoleSeedConfig : IEntityTypeConfiguration<IdentityRole>
{
    public void Configure(EntityTypeBuilder<IdentityRole> builder)
    {
        builder.HasData(
            new IdentityRole
            {
                Id = Roles.AuthorId,
                Name = Roles.Author,
                NormalizedName = Roles.Author.ToUpperInvariant(),
                ConcurrencyStamp = "b3e1f0c2-author-seed"
            },
            new IdentityRole
            {
                Id = Roles.ModeratorId,
                Name = Roles.Moderator,
                NormalizedName = Roles.Moderator.ToUpperInvariant(),
                ConcurrencyStamp = "c4f2a1d3-moderator-seed"
            });
    }
}

internal class IdentityRoleClaimSeedConfig : IEntityTypeConfiguration<IdentityRoleClaim<string>>
{
    public void Configure(EntityTypeBuilder<IdentityRoleClaim<string>> builder)
    {
        // Explicit ids: HasData requires them. Append new rows with new
        // ids rather than renumbering, so existing rows stay untouched.
        builder.HasData(
            Claim(1, Roles.AuthorId, Permissions.PostsCreate),
            Claim(2, Roles.AuthorId, Permissions.PostsEdit),
            Claim(3, Roles.AuthorId, Permissions.PostsDelete),
            Claim(4, Roles.ModeratorId, Permissions.PostsModerate),
            Claim(5, Roles.ModeratorId, Permissions.CommentsDelete));
    }

    private static IdentityRoleClaim<string> Claim(int id, string roleId, string permission) => new()
    {
        Id = id,
        RoleId = roleId,
        ClaimType = Permissions.ClaimType,
        ClaimValue = permission
    };
}
