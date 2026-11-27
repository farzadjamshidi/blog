using System.Reflection;
using Blog.Application.Exceptions;
using MediatR;

namespace Blog.Application.Authorization;

// Runs before every MediatR handler. Requests without [RequiresPermission]
// pass straight through; for the rest:
//   not logged in            → UnauthorizedAccessException (401)
//   missing a permission     → ForbiddenAccessException    (403)
// Living in the pipeline (not the controller) means no caller can reach
// a handler without passing it, whatever the entry point.
public class AuthorizationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    // Read once per request type: a static field in a generic class is
    // separate for each closed type (AuthorizationBehavior<CreatePostCommand, …>,
    // …), so reflection doesn't run on every request.
    private static readonly RequiresPermissionAttribute[] Requirements =
        typeof(TRequest).GetCustomAttributes<RequiresPermissionAttribute>(inherit: true).ToArray();

    private readonly ICurrentUser _currentUser;
    private readonly IPermissionService _permissionService;

    public AuthorizationBehavior(ICurrentUser currentUser, IPermissionService permissionService)
    {
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (Requirements.Length == 0)
        {
            return await next();
        }

        // A validated token without an IdentityId claim can't be checked
        // against roles, so it's treated the same as no token.
        if (!_currentUser.IsAuthenticated || _currentUser.IdentityId is null)
        {
            throw new UnauthorizedAccessException("Authentication is required.");
        }

        var permissions = await _permissionService.GetPermissionsAsync(_currentUser.IdentityId, cancellationToken);

        // AND across attributes, OR within one.
        foreach (var requirement in Requirements)
        {
            if (!requirement.AnyOf.Any(permissions.Contains))
            {
                throw new ForbiddenAccessException(
                    $"Missing permission: {string.Join(" or ", requirement.AnyOf)}.");
            }
        }

        return await next();
    }
}
