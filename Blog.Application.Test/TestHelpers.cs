using Blog.Application.Authorization;
using Blog.Application.Caching;
using Blog.Application.Post;
using Blog.DAL;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;

namespace Blog.Application.Tests;

public sealed record FakeCurrentUser(bool IsAuthenticated, string? IdentityId, Guid? UserProfileId = null)
    : ICurrentUser
{
    public static readonly FakeCurrentUser Anonymous = new(false, null);
}

// Shared setup for authorization tests: real seeded in-memory DB, real
// cache, real PermissionService — only ICurrentUser is faked.
public static class TestHelpers
{
    // EnsureCreated applies the HasData seed (roles + permissions).
    public static DataContext CreateSeededContext()
    {
        var options = new DbContextOptionsBuilder<DataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var ctx = new DataContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    public static ICacheService CreateCache()
        => new DistributedCacheService(
            new MemoryDistributedCache(Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions())));

    // A logged-in user with the given roles and a UserProfileId of their own.
    public static async Task<FakeCurrentUser> CreateUserAsync(DataContext ctx, params string[] roleIds)
    {
        var identityId = Guid.NewGuid().ToString();
        foreach (var roleId in roleIds)
        {
            ctx.UserRoles.Add(new IdentityUserRole<string> { UserId = identityId, RoleId = roleId });
        }
        await ctx.SaveChangesAsync();
        return new FakeCurrentUser(true, identityId, Guid.NewGuid());
    }

    public static IPostAuthorization PostAuthorizationFor(DataContext ctx, ICurrentUser user)
        => new PostAuthorization(user, new PermissionService(ctx, CreateCache()));
}
