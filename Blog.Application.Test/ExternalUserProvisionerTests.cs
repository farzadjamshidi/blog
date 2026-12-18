using Blog.Application.Authorization;
using Blog.Application.Identity.External;
using Blog.DAL;
using Blog.Domain.Aggregates.UserProfileAggregate;
using Blog.Domain.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Blog.Application.Tests.Identity;

public class ExternalUserProvisionerTests
{
    private const string Provider = "keycloak";

    private static ExternalIdentity Alice(bool emailVerified = true, string? email = "alice@example.test")
        => new(Provider, "sub-alice", email, emailVerified, "Alice", "Liddell");

    private static ExternalUserProvisioner CreateProvisioner(DataContext ctx)
        => new(ctx, TestHelpers.CreateUserManager(ctx), NullLogger<ExternalUserProvisioner>.Instance);

    // A user from the old register path: password, profile, Author role.
    private static async Task<(IdentityUser User, Guid ProfileId)> CreateLocalUserAsync(DataContext ctx, string email)
    {
        var userManager = TestHelpers.CreateUserManager(ctx);
        var user = new IdentityUser { UserName = email, Email = email };
        Assert.True((await userManager.CreateAsync(user, "password1")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, Roles.Author)).Succeeded);

        var profile = Domain.Aggregates.UserProfileAggregate.UserProfile.CreateUserProfile(user.Id,
            BasicInfo.CreateBasicInfo("Old", "User", email, "123", new DateTime(1990, 1, 1), "Berlin"));
        ctx.UserProfiles.Add(profile);
        await ctx.SaveChangesAsync();
        return (user, profile.Id);
    }

    [Fact]
    public async Task NewUser_CreatesUserLoginProfileAndAuthorRole()
    {
        await using var ctx = TestHelpers.CreateSeededContext();

        var result = await CreateProvisioner(ctx).ProvisionAsync(Alice());

        Assert.NotNull(result.User);
        var user = await ctx.Users.SingleAsync();
        Assert.Equal(result.User!.IdentityId, user.Id);
        Assert.Equal("alice@example.test", user.UserName);
        Assert.True(user.EmailConfirmed);
        Assert.Null(user.PasswordHash);

        var login = await ctx.UserLogins.SingleAsync();
        Assert.Equal((Provider, "sub-alice", user.Id), (login.LoginProvider, login.ProviderKey, login.UserId));

        var profile = await ctx.UserProfiles.SingleAsync();
        Assert.Equal(result.User.UserProfileId, profile.Id);
        Assert.Equal(("Alice", "Liddell", "alice@example.test"),
            (profile.BasicInfo.FirstName, profile.BasicInfo.LastName, profile.BasicInfo.EmailAddress));
        Assert.Null(profile.BasicInfo.DateOfBirth);
        Assert.Null(profile.BasicInfo.Phone);
        Assert.Null(profile.BasicInfo.CurrentCity);

        var permissions = await new PermissionService(ctx, TestHelpers.CreateCache()).GetPermissionsAsync(user.Id);
        Assert.Contains(Permissions.PostsCreate, permissions);
    }

    [Fact]
    public async Task SameSubjectTwice_ReturnsSameUser_NoDuplicates()
    {
        await using var ctx = TestHelpers.CreateSeededContext();
        var provisioner = CreateProvisioner(ctx);

        var first = await provisioner.ProvisionAsync(Alice());
        var second = await provisioner.ProvisionAsync(Alice());

        Assert.Equal(first.User, second.User);
        Assert.Equal(1, await ctx.Users.CountAsync());
        Assert.Equal(1, await ctx.UserLogins.CountAsync());
        Assert.Equal(1, await ctx.UserProfiles.CountAsync());
    }

    [Fact]
    public async Task ExistingUser_VerifiedEmail_IsLinked()
    {
        await using var ctx = TestHelpers.CreateSeededContext();
        var (user, profileId) = await CreateLocalUserAsync(ctx, "alice@example.test");

        var result = await CreateProvisioner(ctx).ProvisionAsync(Alice(emailVerified: true));

        Assert.Equal(new LinkedUser(user.Id, profileId), result.User);
        Assert.Equal(1, await ctx.Users.CountAsync());
        Assert.Equal(1, await ctx.UserProfiles.CountAsync());
        Assert.Equal(user.Id, (await ctx.UserLogins.SingleAsync()).UserId);
    }

    [Fact]
    public async Task ExistingUser_UnverifiedEmail_IsRefused()
    {
        await using var ctx = TestHelpers.CreateSeededContext();
        await CreateLocalUserAsync(ctx, "alice@example.test");

        var result = await CreateProvisioner(ctx).ProvisionAsync(Alice(emailVerified: false));

        Assert.Null(result.User);
        Assert.Contains("not verified", result.Error);
        Assert.Empty(await ctx.UserLogins.ToListAsync());
    }

    [Fact]
    public async Task NewUser_UnverifiedEmail_IsCreated()
    {
        await using var ctx = TestHelpers.CreateSeededContext();

        var result = await CreateProvisioner(ctx).ProvisionAsync(Alice(emailVerified: false));

        Assert.NotNull(result.User);
        Assert.False((await ctx.Users.SingleAsync()).EmailConfirmed);
    }

    [Fact]
    public async Task NoEmail_IsRefused()
    {
        await using var ctx = TestHelpers.CreateSeededContext();

        var result = await CreateProvisioner(ctx).ProvisionAsync(Alice(email: null));

        Assert.Null(result.User);
        Assert.Empty(await ctx.Users.ToListAsync());
    }
}
