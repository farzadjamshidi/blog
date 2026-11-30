using Blog.Application.Exceptions;
using Blog.Application.Post.CommandHandlers;
using Blog.Application.Post.Commands;
using Blog.DAL;
using Blog.Domain.Authorization;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Blog.Application.Tests.TestHelpers;
using PostEntity = Blog.Domain.Aggregates.PostAggregate.Post;

namespace Blog.Application.Tests.Post.CommandHandlers;

// Resource-based authorization on Update/Delete post: the author OR a
// moderator (posts.moderate) may change it; anyone else gets 403.
public class PostOwnershipTests
{
    private static async Task<PostEntity> SeedPostAsync(DataContext ctx, Guid authorProfileId)
    {
        var post = PostEntity.CreatePost(authorProfileId, "original text");
        ctx.Posts.Add(post);
        await ctx.SaveChangesAsync();
        return post;
    }

    private static Task<PostEntity?> UpdateAs(DataContext ctx, FakeCurrentUser user, Guid postId, string text)
        => new UpdatePostCommandHandler(ctx, PostAuthorizationFor(ctx, user))
            .Handle(new UpdatePostCommand { Id = postId, Text = text }, CancellationToken.None);

    private static Task<PostEntity?> DeleteAs(DataContext ctx, FakeCurrentUser user, Guid postId)
        => new DeletePostCommandHandler(ctx, PostAuthorizationFor(ctx, user))
            .Handle(new DeletePostCommand { Id = postId }, CancellationToken.None);

    [Fact]
    public async Task Update_ByAuthor_UpdatesText()
    {
        await using var ctx = CreateSeededContext();
        var author = await CreateUserAsync(ctx, Roles.AuthorId);
        var post = await SeedPostAsync(ctx, author.UserProfileId!.Value);

        var result = await UpdateAs(ctx, author, post.Id, "edited");

        Assert.Equal("edited", result!.Text);
    }

    [Fact]
    public async Task Update_ByOtherAuthor_ThrowsForbiddenAndLeavesPostUnchanged()
    {
        await using var ctx = CreateSeededContext();
        var owner = await CreateUserAsync(ctx, Roles.AuthorId);
        var other = await CreateUserAsync(ctx, Roles.AuthorId);
        var post = await SeedPostAsync(ctx, owner.UserProfileId!.Value);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => UpdateAs(ctx, other, post.Id, "hijacked"));

        var saved = await ctx.Posts.AsNoTracking().SingleAsync(p => p.Id == post.Id);
        Assert.Equal("original text", saved.Text);
    }

    [Fact]
    public async Task Update_ByModerator_UpdatesSomeoneElsesPost()
    {
        await using var ctx = CreateSeededContext();
        var owner = await CreateUserAsync(ctx, Roles.AuthorId);
        var moderator = await CreateUserAsync(ctx, Roles.ModeratorId);
        var post = await SeedPostAsync(ctx, owner.UserProfileId!.Value);

        var result = await UpdateAs(ctx, moderator, post.Id, "moderated");

        Assert.Equal("moderated", result!.Text);
    }

    [Fact]
    public async Task Delete_ByAuthor_RemovesPost()
    {
        await using var ctx = CreateSeededContext();
        var author = await CreateUserAsync(ctx, Roles.AuthorId);
        var post = await SeedPostAsync(ctx, author.UserProfileId!.Value);

        Assert.NotNull(await DeleteAs(ctx, author, post.Id));
        Assert.False(await ctx.Posts.AnyAsync(p => p.Id == post.Id));
    }

    [Fact]
    public async Task Delete_ByOtherAuthor_ThrowsForbiddenAndKeepsPost()
    {
        await using var ctx = CreateSeededContext();
        var owner = await CreateUserAsync(ctx, Roles.AuthorId);
        var other = await CreateUserAsync(ctx, Roles.AuthorId);
        var post = await SeedPostAsync(ctx, owner.UserProfileId!.Value);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => DeleteAs(ctx, other, post.Id));

        Assert.True(await ctx.Posts.AnyAsync(p => p.Id == post.Id));
    }

    [Fact]
    public async Task Delete_ByModerator_RemovesSomeoneElsesPost()
    {
        await using var ctx = CreateSeededContext();
        var owner = await CreateUserAsync(ctx, Roles.AuthorId);
        var moderator = await CreateUserAsync(ctx, Roles.ModeratorId);
        var post = await SeedPostAsync(ctx, owner.UserProfileId!.Value);

        Assert.NotNull(await DeleteAs(ctx, moderator, post.Id));
        Assert.False(await ctx.Posts.AnyAsync(p => p.Id == post.Id));
    }

    [Fact]
    public async Task Update_MissingPost_ReturnsNull()
    {
        // Not-found is still checked before authorization, so the
        // controller keeps returning 404 for ids that don't exist.
        await using var ctx = CreateSeededContext();
        var user = await CreateUserAsync(ctx, Roles.AuthorId);

        Assert.Null(await UpdateAs(ctx, user, Guid.NewGuid(), "x"));
    }
}
