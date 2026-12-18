using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Blog.DAL.Configurations;

internal class IdentityUserLoginConfig : IEntityTypeConfiguration<IdentityUserLogin<string>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<string>> builder)
    {
        // Identity's standard key: one external account maps to exactly one local user.
        builder.HasKey(l => new { l.LoginProvider, l.ProviderKey });
        builder.Property(l => l.UserId).IsRequired();
        builder.HasIndex(l => l.UserId);
    }
}
