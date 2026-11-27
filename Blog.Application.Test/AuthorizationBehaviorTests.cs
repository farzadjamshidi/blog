using Blog.Application.Authorization;
using Blog.Application.Caching;
using Blog.Application.Exceptions;
using Blog.DAL;
using Blog.Domain.Authorization;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace Blog.Application.Tests.Authorization;

// Test-only request types, one per attribute shape.
public class NoAttributeRequest : IRequest<string> { }

[RequiresPermission(Permissions.PostsCreate)]
public class NeedsCreateRequest : IRequest<string> { }

[RequiresPermission(Permissions.PostsEdit, Permissions.PostsModerate)]
public class NeedsEditOrModerateRequest : IRequest<string> { }

[RequiresPermission(Permissions.PostsCreate)]
[RequiresPermission(Permissions.PostsModerate)]
public class NeedsCreateAndModerateRequest : IRequest<string> { }

public class AuthorizationBehaviorTests
{
    private sealed record FakeCurrentUser(bool IsAuthenticated, string? IdentityId, Guid? UserProfileId = null)
        : ICurrentUser;

    private static readonly FakeCurrentUser Anonymous = new(false, null);

    // Real PermissionService over the seeded in-memory DB and a real
    // in-memory cache: only ICurrentUser is faked.
    private static async Task<(IPermissionService service, DataContext ctx)> CreatePermissionsAsync()
    {
        var options = new DbContextOptionsBuilder<DataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var ctx = new DataContext(options);
        await ctx.Database.EnsureCreatedAsync();

        var cache = new DistributedCacheService(
            new MemoryDistributedCache(Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())));

        return (new PermissionService(ctx, cache), ctx);
    }

    private static async Task<FakeCurrentUser> UserWithRolesAsync(DataContext ctx, params string[] roleIds)
    {
        var identityId = Guid.NewGuid().ToString();
        foreach (var roleId in roleIds)
        {
            ctx.UserRoles.Add(new IdentityUserRole<string> { UserId = identityId, RoleId = roleId });
        }
        await ctx.SaveChangesAsync();
        return new FakeCurrentUser(true, identityId);
    }

    // Runs the behavior and reports whether the "handler" (next) was reached.
    private static async Task<bool> RunAsync<TRequest>(TRequest request, ICurrentUser user, IPermissionService permissions)
        where TRequest : IRequest<string>
    {
        var reached = false;
        var behavior = new AuthorizationBehavior<TRequest, string>(user, permissions);

        await behavior.Handle(request, () =>
        {
            reached = true;
            return Task.FromResult("ok");
        }, CancellationToken.None);

        return reached;
    }

    [Fact]
    public async Task NoAttribute_PassesThrough_EvenForAnonymous()
    {
        var (permissions, ctx) = await CreatePermissionsAsync();
        await using var _ = ctx;

        Assert.True(await RunAsync(new NoAttributeRequest(), Anonymous, permissions));
    }

    [Fact]
    public async Task Attribute_Anonymous_ThrowsUnauthorized()
    {
        var (permissions, ctx) = await CreatePermissionsAsync();
        await using var _ = ctx;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => RunAsync(new NeedsCreateRequest(), Anonymous, permissions));
    }

    [Fact]
    public async Task Attribute_AuthenticatedWithoutIdentityId_ThrowsUnauthorized()
    {
        var (permissions, ctx) = await CreatePermissionsAsync();
        await using var _ = ctx;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => RunAsync(new NeedsCreateRequest(), new FakeCurrentUser(true, null), permissions));
    }

    [Fact]
    public async Task Author_WithRequiredPermission_ReachesHandler()
    {
        var (permissions, ctx) = await CreatePermissionsAsync();
        await using var _ = ctx;
        var author = await UserWithRolesAsync(ctx, Roles.AuthorId);

        Assert.True(await RunAsync(new NeedsCreateRequest(), author, permissions));
    }

    [Fact]
    public async Task UserWithoutRoles_ThrowsForbidden()
    {
        var (permissions, ctx) = await CreatePermissionsAsync();
        await using var _ = ctx;
        var noRoles = await UserWithRolesAsync(ctx);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => RunAsync(new NeedsCreateRequest(), noRoles, permissions));
    }

    [Fact]
    public async Task AnyOf_ModeratorOnly_SatisfiesEditOrModerate()
    {
        var (permissions, ctx) = await CreatePermissionsAsync();
        await using var _ = ctx;
        var moderatorOnly = await UserWithRolesAsync(ctx, Roles.ModeratorId);

        Assert.True(await RunAsync(new NeedsEditOrModerateRequest(), moderatorOnly, permissions));
    }

    [Fact]
    public async Task AllOf_AuthorLackingModerate_ThrowsForbidden()
    {
        var (permissions, ctx) = await CreatePermissionsAsync();
        await using var _ = ctx;
        var author = await UserWithRolesAsync(ctx, Roles.AuthorId);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => RunAsync(new NeedsCreateAndModerateRequest(), author, permissions));
    }

    [Fact]
    public async Task AllOf_AuthorAndModerator_ReachesHandler()
    {
        var (permissions, ctx) = await CreatePermissionsAsync();
        await using var _ = ctx;
        var both = await UserWithRolesAsync(ctx, Roles.AuthorId, Roles.ModeratorId);

        Assert.True(await RunAsync(new NeedsCreateAndModerateRequest(), both, permissions));
    }
}
