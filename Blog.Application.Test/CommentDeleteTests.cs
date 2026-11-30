using Blog.Application.Exceptions;
using Blog.Application.Post.CommandHandlers;
using Blog.Application.Post.Commands;
using Blog.DAL;
using Blog.Domain.Aggregates.PostAggregate;
using Blog.Domain.Authorization;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Blog.Application.Tests.TestHelpers;
using PostEntity = Blog.Domain.Aggregates.PostAggregate.Post;

namespace Blog.Application.Tests.Post.CommandHandlers;

// Delete comment: the comment's author, the post's author, or anyone with
// comments.delete (Moderator). Everyone else gets 403.
public class CommentDeleteTests
{
    private record Scenario(DataContext Ctx, PostEntity Post, PostComment Comment,
        FakeCurrentUser PostAuthor, FakeCurrentUser Commenter);

    // Post by one Author, commented on by another Author.
    private static async Task<Scenario> SeedAsync()
    {
        var ctx = CreateSeededContext();
        var postAuthor = await CreateUserAsync(ctx, Roles.AuthorId);
        var commenter = await CreateUserAsync(ctx, Roles.AuthorId);

        var post = PostEntity.CreatePost(postAuthor.UserProfileId!.Value, "a post");
        var comment = PostComment.CreatePostComment(post.Id, commenter.UserProfileId!.Value, "a comment");
        post.AddComment(comment);
        ctx.Posts.Add(post);
        await ctx.SaveChangesAsync();

        return new Scenario(ctx, post, comment, postAuthor, commenter);
    }

    private static Task<PostComment?> DeleteAs(DataContext ctx, FakeCurrentUser user, Guid postId, Guid commentId)
        => new DeletePostCommentCommandHandler(ctx, PostAuthorizationFor(ctx, user))
            .Handle(new DeletePostCommentCommand { PostId = postId, CommentId = commentId }, CancellationToken.None);

    private static Task<bool> CommentExists(DataContext ctx, Guid commentId)
        => ctx.Set<PostComment>().AnyAsync(c => c.Id == commentId);

    [Fact]
    public async Task CommentAuthor_CanDelete()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;

        Assert.NotNull(await DeleteAs(s.Ctx, s.Commenter, s.Post.Id, s.Comment.Id));
        Assert.False(await CommentExists(s.Ctx, s.Comment.Id));
    }

    [Fact]
    public async Task PostAuthor_CanDeleteOthersCommentOnTheirPost()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;

        Assert.NotNull(await DeleteAs(s.Ctx, s.PostAuthor, s.Post.Id, s.Comment.Id));
        Assert.False(await CommentExists(s.Ctx, s.Comment.Id));
    }

    [Fact]
    public async Task Moderator_CanDeleteAnyComment()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var moderator = await CreateUserAsync(s.Ctx, Roles.ModeratorId);

        Assert.NotNull(await DeleteAs(s.Ctx, moderator, s.Post.Id, s.Comment.Id));
        Assert.False(await CommentExists(s.Ctx, s.Comment.Id));
    }

    [Fact]
    public async Task UnrelatedAuthor_ThrowsForbiddenAndKeepsComment()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var stranger = await CreateUserAsync(s.Ctx, Roles.AuthorId);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => DeleteAs(s.Ctx, stranger, s.Post.Id, s.Comment.Id));
        Assert.True(await CommentExists(s.Ctx, s.Comment.Id));
    }

    [Fact]
    public async Task MissingComment_ReturnsNull()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;

        Assert.Null(await DeleteAs(s.Ctx, s.PostAuthor, s.Post.Id, Guid.NewGuid()));
        Assert.True(await CommentExists(s.Ctx, s.Comment.Id));
    }

    [Fact]
    public async Task MissingPost_ReturnsNull()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;

        Assert.Null(await DeleteAs(s.Ctx, s.Commenter, Guid.NewGuid(), s.Comment.Id));
    }
}
