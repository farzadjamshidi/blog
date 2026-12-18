using Blog.Application.Authorization;
using Blog.Application.Caching;
using Blog.Application.Post;
using Blog.DAL;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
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
            // In-memory has no transactions; handlers that open one still run.
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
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

    // Real UserManager + EF user store over the given context.
    public static UserManager<IdentityUser> CreateUserManager(DataContext ctx)
        => new(
            new UserStore<IdentityUser>(ctx),
            Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
            new PasswordHasher<IdentityUser>(),
            new IUserValidator<IdentityUser>[] { new UserValidator<IdentityUser>() },
            Array.Empty<IPasswordValidator<IdentityUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            NullLogger<UserManager<IdentityUser>>.Instance);
}
