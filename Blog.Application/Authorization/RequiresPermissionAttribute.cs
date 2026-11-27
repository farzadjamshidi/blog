namespace Blog.Application.Authorization;

// Declares the permission(s) a MediatR request needs; enforced by
// AuthorizationBehavior before the handler runs.
//
//   [RequiresPermission(A, B)]                       → A OR B
//   [RequiresPermission(A)] [RequiresPermission(B)]  → A AND B
//
// This is the coarse check ("may this user edit posts at all?"). The
// fine-grained, resource-based check ("this post?") stays in the handler,
// which is the only place that has the loaded entity.
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
public sealed class RequiresPermissionAttribute : Attribute
{
    public RequiresPermissionAttribute(params string[] anyOf)
    {
        if (anyOf.Length == 0)
        {
            throw new ArgumentException("At least one permission is required.", nameof(anyOf));
        }

        AnyOf = anyOf;
    }

    public IReadOnlyList<string> AnyOf { get; }
}
