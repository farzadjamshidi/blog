using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Blog.DAL.Configurations;

internal class IdentityUserRoleConfig : IEntityTypeConfiguration<IdentityUserRole<string>>
{
    public void Configure(EntityTypeBuilder<IdentityUserRole<string>> builder)
    {
        // Composite key: one row per (user, role) pair. It used to be
        // RoleId alone, which allowed each role to be held by only one
        // user. (Needed by hand because DataContext doesn't call
        // base.OnModelCreating, which would normally configure this.)
        builder.HasKey(iur => new { iur.UserId, iur.RoleId });
    }
}