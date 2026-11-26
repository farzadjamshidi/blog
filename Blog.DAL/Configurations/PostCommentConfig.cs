using Blog.Domain.Aggregates.PostAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Blog.DAL.Configurations;

internal class PostCommentConfig : IEntityTypeConfiguration<PostComment>
{
    public void Configure(EntityTypeBuilder<PostComment> builder)
    {
        // NoAction, not the conventional Cascade: SQL Server rejects a
        // second cascade path to PostComment (error 1785), since
        // UserProfiles → Posts → PostComment already cascades. Deleting a
        // profile therefore has to remove that user's comments on other
        // people's posts explicitly (DeleteUserProfileCommandHandler).
        builder.HasOne(comment => comment.UserProfile)
            .WithMany()
            .HasForeignKey(comment => comment.UserProfileId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
