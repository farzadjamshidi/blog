using Blog.Application.Exceptions;
using Blog.Application.Post.CommandHandlers;
using Blog.Application.Post.Commands;
using Blog.DAL;
using Microsoft.EntityFrameworkCore;
using Xunit;
using PostEntity = Blog.Domain.Aggregates.PostAggregate.Post;

namespace Blog.Application.Tests.Post.CommandHandlers;

// Resource-based authorization on Update/Delete: only the post's author
// may change it. Before this check any authenticated user could edit or
// delete any post by id (Broken Object-Level Authorization).
public class PostOwnershipTests
{
    private static DataContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<DataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new DataContext(options);
    }

    private static async Task<PostEntity> SeedPostAsync(DataContext ctx, Guid authorId)
    {
        var post = PostEntity.CreatePost(authorId, "original text");
        ctx.Posts.Add(post);
        await ctx.SaveChangesAsync();
        return post;
    }

    [Fact]
    public async Task Update_ByAuthor_UpdatesText()
    {
        await using var ctx = CreateInMemoryContext();
        var authorId = Guid.NewGuid();
        var post = await SeedPostAsync(ctx, authorId);

        var result = await new UpdatePostCommandHandler(ctx).Handle(new UpdatePostCommand
        {
            Id = post.Id,
            UserProfileId = authorId,
            Text = "edited"
        }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("edited", result!.Text);
    }

    [Fact]
    public async Task Update_ByOtherUser_ThrowsForbiddenAndLeavesPostUnchanged()
    {
        await using var ctx = CreateInMemoryContext();
        var post = await SeedPostAsync(ctx, Guid.NewGuid());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            new UpdatePostCommandHandler(ctx).Handle(new UpdatePostCommand
            {
                Id = post.Id,
                UserProfileId = Guid.NewGuid(),
                Text = "hijacked"
            }, CancellationToken.None));

        var saved = await ctx.Posts.AsNoTracking().SingleAsync(p => p.Id == post.Id);
        Assert.Equal("original text", saved.Text);
    }

    [Fact]
    public async Task Delete_ByAuthor_RemovesPost()
    {
        await using var ctx = CreateInMemoryContext();
        var authorId = Guid.NewGuid();
        var post = await SeedPostAsync(ctx, authorId);

        var result = await new DeletePostCommandHandler(ctx).Handle(new DeletePostCommand
        {
            Id = post.Id,
            UserProfileId = authorId
        }, CancellationToken.None);

        Assert.NotNull(result);
        Assert.False(await ctx.Posts.AnyAsync(p => p.Id == post.Id));
    }

    [Fact]
    public async Task Delete_ByOtherUser_ThrowsForbiddenAndKeepsPost()
    {
        await using var ctx = CreateInMemoryContext();
        var post = await SeedPostAsync(ctx, Guid.NewGuid());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            new DeletePostCommandHandler(ctx).Handle(new DeletePostCommand
            {
                Id = post.Id,
                UserProfileId = Guid.NewGuid()
            }, CancellationToken.None));

        Assert.True(await ctx.Posts.AnyAsync(p => p.Id == post.Id));
    }

    [Fact]
    public async Task Update_MissingPost_ReturnsNull()
    {
        // Not-found is still checked before ownership, so the controller
        // keeps returning 404 for ids that don't exist.
        await using var ctx = CreateInMemoryContext();

        var result = await new UpdatePostCommandHandler(ctx).Handle(new UpdatePostCommand
        {
            Id = Guid.NewGuid(),
            UserProfileId = Guid.NewGuid(),
            Text = "x"
        }, CancellationToken.None);

        Assert.Null(result);
    }
}
