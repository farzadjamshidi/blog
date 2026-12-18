using Blog.Domain.Aggregates.PostAggregate;
using Blog.Domain.Aggregates.UserProfileAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Blog.DAL.Configurations;

internal class PostInteractionConfig : IEntityTypeConfiguration<PostInteraction>
{
    public void Configure(EntityTypeBuilder<PostInteraction> builder)
    {
        // NoAction for the same reason as PostCommentConfig: UserProfiles →
        // Posts → PostInteraction already cascades. Deleting a profile has to
        // remove that user's reactions explicitly (DeleteUserProfileCommandHandler).
        builder.HasOne<UserProfile>()
            .WithMany()
            .HasForeignKey(interaction => interaction.UserProfileId)
            .IsRequired()
            .OnDelete(DeleteBehavior.NoAction);

        // One reaction of each type per user and post.
        builder.HasIndex(interaction => new { interaction.PostId, interaction.UserProfileId, interaction.Type })
            .IsUnique();
    }
}
