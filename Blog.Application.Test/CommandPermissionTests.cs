using System.Reflection;
using Blog.Application.Authorization;
using Blog.Application.Post.Commands;
using Blog.Domain.Authorization;
using Xunit;

namespace Blog.Application.Tests.Authorization;

// Pins which permission each command requires. Deleting or changing an
// attribute by accident would silently open (or close) an endpoint, so
// that has to fail a test instead.
public class CommandPermissionTests
{
    public static TheoryData<Type, string[]> Expected => new()
    {
        { typeof(CreatePostCommand), new[] { Permissions.PostsCreate } },
        { typeof(UpdatePostCommand), new[] { Permissions.PostsEdit, Permissions.PostsModerate } },
        { typeof(DeletePostCommand), new[] { Permissions.PostsDelete, Permissions.PostsModerate } },
    };

    [Theory]
    [MemberData(nameof(Expected))]
    public void Command_RequiresExpectedPermissions(Type command, string[] anyOf)
    {
        var requirement = Assert.Single(command.GetCustomAttributes<RequiresPermissionAttribute>());
        Assert.Equal(anyOf, requirement.AnyOf);
    }
}
