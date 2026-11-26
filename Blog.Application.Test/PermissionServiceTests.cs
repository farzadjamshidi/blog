using Blog.Application.Authorization;
using Blog.Application.Caching;
using Blog.DAL;
using Blog.Domain.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace Blog.Application.Tests.Authorization;

public class PermissionServiceTests
{
    // EnsureCreated applies the model's HasData seed, so these tests run
    // against the real seeded roles/permissions (RoleSeedConfig), not
    // hand-made copies of them.
    private static DataContext CreateSeededContext()
    {
        var options = new DbContextOptionsBuilder<DataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var ctx = new DataContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    // The real cache service over an in-memory IDistributedCache: tests
    // the actual serialize/deserialize round trip, not a mock.
    private static ICacheService CreateCache()
        => new DistributedCacheService(
            new MemoryDistributedCache(Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())));

    private static async Task<string> CreateUserWithRolesAsync(DataContext ctx, params string[] roleIds)
    {
        var userId = Guid.NewGuid().ToString();
        foreach (var roleId in roleIds)
        {
            ctx.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = roleId });
        }
        await ctx.SaveChangesAsync();
        return userId;
    }

    [Fact]
    public async Task Author_GetsSeededAuthorPermissions()
    {
        await using var ctx = CreateSeededContext();
        var userId = await CreateUserWithRolesAsync(ctx, Roles.AuthorId);

        var permissions = await new PermissionService(ctx, CreateCache()).GetPermissionsAsync(userId);

        Assert.Equal(
            new[] { Permissions.PostsCreate, Permissions.PostsDelete, Permissions.PostsEdit },
            permissions.Order());
    }

    [Fact]
    public async Task AuthorAndModerator_GetsUnionOfBothRoles()
    {
        await using var ctx = CreateSeededContext();
        var userId = await CreateUserWithRolesAsync(ctx, Roles.AuthorId, Roles.ModeratorId);

        var permissions = await new PermissionService(ctx, CreateCache()).GetPermissionsAsync(userId);

        Assert.Equal(5, permissions.Count);
        Assert.Contains(Permissions.PostsCreate, permissions);
        Assert.Contains(Permissions.PostsModerate, permissions);
        Assert.Contains(Permissions.CommentsDelete, permissions);
    }

    [Fact]
    public async Task UserWithoutRoles_GetsNoPermissions()
    {
        await using var ctx = CreateSeededContext();

        var permissions = await new PermissionService(ctx, CreateCache())
            .GetPermissionsAsync(Guid.NewGuid().ToString());

        Assert.Empty(permissions);
    }

    [Fact]
    public async Task HasPermission_ReflectsRoles()
    {
        await using var ctx = CreateSeededContext();
        var userId = await CreateUserWithRolesAsync(ctx, Roles.AuthorId);
        var service = new PermissionService(ctx, CreateCache());

        Assert.True(await service.HasPermissionAsync(userId, Permissions.PostsEdit));
        Assert.False(await service.HasPermissionAsync(userId, Permissions.PostsModerate));
    }

    [Fact]
    public async Task SecondCall_IsServedFromCache_UntilInvalidated()
    {
        await using var ctx = CreateSeededContext();
        var userId = await CreateUserWithRolesAsync(ctx, Roles.AuthorId);
        var service = new PermissionService(ctx, CreateCache());

        await service.GetPermissionsAsync(userId); // populates the cache

        // Remove the role directly in the DB. If the next call hit the DB
        // it would come back empty, so a non-empty result proves it came
        // from the cache.
        ctx.UserRoles.RemoveRange(ctx.UserRoles.Where(ur => ur.UserId == userId));
        await ctx.SaveChangesAsync();

        Assert.Equal(3, (await service.GetPermissionsAsync(userId)).Count);

        await service.InvalidateAsync(userId);

        Assert.Empty(await service.GetPermissionsAsync(userId));
    }
}
