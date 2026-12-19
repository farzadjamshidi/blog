using Blog.Application.Exceptions;
using Blog.Application.Post;
using Blog.Application.Post.CommandHandlers;
using Blog.Application.Post.Commands;
using Blog.Application.Post.Queries;
using Blog.Application.Post.QueryHandlers;
using Blog.DAL;
using Blog.Domain.Aggregates.PostAggregate;
using Blog.Domain.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Xunit;
using static Blog.Application.Tests.TestHelpers;
using PostEntity = Blog.Domain.Aggregates.PostAggregate.Post;

namespace Blog.Application.Tests.Post.CommandHandlers;

// Reactions belong to one user: one of each type per user and post, and only
// the owner removes it. The unique index, foreign keys and parallel adds need
// a real SQL Server, so they aren't covered here.
public class PostInteractionTests
{
    private record Scenario(DataContext Ctx, PostEntity Post, FakeCurrentUser PostAuthor, FakeCurrentUser Other);

    private static async Task<Scenario> SeedAsync()
    {
        var ctx = CreateSeededContext();
        var postAuthor = await CreateUserAsync(ctx, Roles.AuthorId);
        var other = await CreateUserAsync(ctx, Roles.AuthorId);
        var post = await SeedPostAsync(ctx, postAuthor);

        return new Scenario(ctx, post, postAuthor, other);
    }

    private static async Task<PostEntity> SeedPostAsync(DataContext ctx, FakeCurrentUser author)
    {
        var post = PostEntity.CreatePost(author.UserProfileId!.Value, "a post");
        ctx.Posts.Add(post);
        await ctx.SaveChangesAsync();
        return post;
    }

    // A second context on the same database, like a parallel request.
    private static DataContext SameDatabase(DataContext ctx)
        => new((DbContextOptions)ctx.GetService<IDbContextOptions>());

    // Every operation gets its own context, as every request does.
    private static async Task<PostInteraction?> AddAs(DataContext db, FakeCurrentUser user, Guid postId, InteractionType type)
    {
        await using var ctx = SameDatabase(db);
        return await new CreatePostInteractionCommandHandler(ctx).Handle(
            new CreatePostInteractionCommand { PostId = postId, UserProfileId = user.UserProfileId!.Value, Type = type },
            CancellationToken.None);
    }

    private static Task<PostInteraction?> RemoveAs(DataContext db, FakeCurrentUser user, Guid postId, Guid interactionId)
        => RemoveWith(db, PostAuthorizationFor(db, user), postId, interactionId);

    private static async Task<PostInteraction?> RemoveWith(
        DataContext db, IPostAuthorization authorization, Guid postId, Guid interactionId)
    {
        await using var ctx = SameDatabase(db);
        return await new DeletePostInteractionCommandHandler(ctx, authorization).Handle(
            new DeletePostInteractionCommand { PostId = postId, InteractionId = interactionId }, CancellationToken.None);
    }

    private static async Task<List<PostInteraction>> OwnOf(DataContext db, FakeCurrentUser user, Guid postId)
    {
        await using var ctx = SameDatabase(db);
        return (await new GetOwnPostInteractionsQueryHandler(ctx).Handle(
            new GetOwnPostInteractionsQuery { PostId = postId, UserProfileId = user.UserProfileId!.Value },
            CancellationToken.None)).ToList();
    }

    private static Task<List<PostInteraction>> AllAsync(DataContext db)
        => db.Set<PostInteraction>().AsNoTracking().ToListAsync();

    [Fact]
    public async Task Add_SavesOneReactionPerUserAndType_WithItsOwner()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;

        // The post's author reacts to their own post too.
        await AddAs(s.Ctx, s.PostAuthor, s.Post.Id, InteractionType.Like);
        await AddAs(s.Ctx, s.PostAuthor, s.Post.Id, InteractionType.Love);
        await AddAs(s.Ctx, s.Other, s.Post.Id, InteractionType.Like);

        var saved = (await AllAsync(s.Ctx)).Select(i => (i.PostId, i.UserProfileId, i.Type)).ToHashSet();
        Assert.Equal(new HashSet<(Guid, Guid, InteractionType)>
        {
            (s.Post.Id, s.PostAuthor.UserProfileId!.Value, InteractionType.Like),
            (s.Post.Id, s.PostAuthor.UserProfileId!.Value, InteractionType.Love),
            (s.Post.Id, s.Other.UserProfileId!.Value, InteractionType.Like),
        }, saved);
        Assert.Equal(3, (await AllAsync(s.Ctx)).Count);
    }

    [Fact]
    public async Task Add_MissingPost_ReturnsNull()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;

        Assert.Null(await AddAs(s.Ctx, s.Other, Guid.NewGuid(), InteractionType.Like));
        Assert.Empty(await AllAsync(s.Ctx));
    }

    [Fact]
    public async Task Add_Repeated_ReturnsTheExistingReaction()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;

        var first = await AddAs(s.Ctx, s.Other, s.Post.Id, InteractionType.Like);
        var second = await AddAs(s.Ctx, s.Other, s.Post.Id, InteractionType.Like);

        Assert.Equal(first!.Id, second!.Id);
        Assert.Single(await AllAsync(s.Ctx));
    }

    [Fact]
    public async Task Remove_ByOwner_DeletesOnlyThatReaction()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var like = await AddAs(s.Ctx, s.Other, s.Post.Id, InteractionType.Like);
        var love = await AddAs(s.Ctx, s.Other, s.Post.Id, InteractionType.Love);
        var othersLike = await AddAs(s.Ctx, s.PostAuthor, s.Post.Id, InteractionType.Like);

        Assert.NotNull(await RemoveAs(s.Ctx, s.Other, s.Post.Id, like!.Id));

        var left = (await AllAsync(s.Ctx)).Select(i => i.Id).ToHashSet();
        Assert.Equal(new HashSet<Guid> { love!.Id, othersLike!.Id }, left);
    }

    [Fact]
    public async Task Remove_ByAnyoneElse_ThrowsForbiddenAndKeepsReaction()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var stranger = await CreateUserAsync(s.Ctx, Roles.AuthorId);
        var moderator = await CreateUserAsync(s.Ctx, Roles.ModeratorId);
        var like = await AddAs(s.Ctx, s.Other, s.Post.Id, InteractionType.Like);

        foreach (var user in new[] { stranger, s.PostAuthor, moderator, FakeCurrentUser.Anonymous })
        {
            await Assert.ThrowsAsync<ForbiddenAccessException>(
                () => RemoveAs(s.Ctx, user, s.Post.Id, like!.Id));
        }

        Assert.Single(await AllAsync(s.Ctx));
    }

    [Fact]
    public async Task Remove_AlreadyRemovedOrUnknown_ReturnsNull()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var like = await AddAs(s.Ctx, s.Other, s.Post.Id, InteractionType.Like);
        await RemoveAs(s.Ctx, s.Other, s.Post.Id, like!.Id);

        Assert.Null(await RemoveAs(s.Ctx, s.Other, s.Post.Id, like.Id));
        Assert.Null(await RemoveAs(s.Ctx, s.Other, s.Post.Id, Guid.NewGuid()));
    }

    [Fact]
    public async Task Remove_ReactionOnAnotherPost_ReturnsNullAndKeepsIt()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var otherPost = await SeedPostAsync(s.Ctx, s.PostAuthor);
        var like = await AddAs(s.Ctx, s.Other, otherPost.Id, InteractionType.Like);

        Assert.Null(await RemoveAs(s.Ctx, s.Other, s.Post.Id, like!.Id));
        Assert.Single(await AllAsync(s.Ctx));
    }

    [Fact]
    public async Task Remove_LostToAParallelRemove_ReturnsNull()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var like = await AddAs(s.Ctx, s.Other, s.Post.Id, InteractionType.Like);

        // The other request wins after this one has loaded the reaction.
        var authorization = new RunDuringCheck(() =>
        {
            using var parallel = SameDatabase(s.Ctx);
            parallel.Remove(parallel.Set<PostInteraction>().Single(i => i.Id == like!.Id));
            parallel.SaveChanges();
        });

        Assert.Null(await RemoveWith(s.Ctx, authorization, s.Post.Id, like!.Id));
        Assert.Empty(await AllAsync(s.Ctx));
    }

    [Fact]
    public async Task OwnInteractions_ReturnsOnlyTheCallersReactionsOnThatPost()
    {
        var s = await SeedAsync();
        await using var _ = s.Ctx;
        var otherPost = await SeedPostAsync(s.Ctx, s.PostAuthor);
        var stranger = await CreateUserAsync(s.Ctx, Roles.AuthorId);
        var like = await AddAs(s.Ctx, s.Other, s.Post.Id, InteractionType.Like);
        var love = await AddAs(s.Ctx, s.Other, s.Post.Id, InteractionType.Love);
        var authorsLike = await AddAs(s.Ctx, s.PostAuthor, s.Post.Id, InteractionType.Like);
        await AddAs(s.Ctx, s.Other, otherPost.Id, InteractionType.Wow);

        Assert.Equal(new[] { like!.Id, love!.Id }, (await OwnOf(s.Ctx, s.Other, s.Post.Id)).Select(i => i.Id));
        Assert.Equal(new[] { authorsLike!.Id }, (await OwnOf(s.Ctx, s.PostAuthor, s.Post.Id)).Select(i => i.Id));
        Assert.Empty(await OwnOf(s.Ctx, stranger, s.Post.Id));
    }

    // Allows the removal, but runs something first.
    private sealed class RunDuringCheck(Action action) : IPostAuthorization
    {
        public bool CanRemoveInteraction(Guid ownerId)
        {
            action();
            return true;
        }

        public Task<bool> CanModifyPostAsync(Guid postAuthorId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<bool> CanDeleteCommentAsync(Guid commentAuthorId, Guid postAuthorId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
