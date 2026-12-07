using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Blog.DAL.Configurations;

internal class IdentityUserConfig : IEntityTypeConfiguration<IdentityUser>
{
    public void Configure(EntityTypeBuilder<IdentityUser> builder)
    {
        // Same indexes Identity's base.OnModelCreating would add.
        builder.Property(u => u.NormalizedUserName).HasMaxLength(256);
        builder.Property(u => u.NormalizedEmail).HasMaxLength(256);
        builder.HasIndex(u => u.NormalizedUserName).HasDatabaseName("UserNameIndex").IsUnique()
            .HasFilter("[NormalizedUserName] IS NOT NULL");
        builder.HasIndex(u => u.NormalizedEmail).HasDatabaseName("EmailIndex");
    }
}
