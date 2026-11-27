namespace Blog.Application.Authorization;

// "Who is making this request?" for the Application layer, without
// depending on HttpContext. The API implements it from the JWT claims
// (HttpCurrentUser); tests can supply a fake. Never throws: anonymous
// callers get IsAuthenticated = false and nulls, and each caller decides
// what that means (e.g. AuthorizationBehavior turns it into a 401).
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    // Identity user id (the "IdentityId" claim). Keys UserRoles, so it's
    // what IPermissionService needs.
    string? IdentityId { get; }

    // UserProfile id (the "UserProfileId" claim). What Posts/Comments
    // store as their author, so it's what ownership checks compare.
    Guid? UserProfileId { get; }
}
