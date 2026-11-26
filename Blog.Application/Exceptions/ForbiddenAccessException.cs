namespace Blog.Application.Exceptions;

// The caller is authenticated (otherwise they'd get 401 before reaching
// a handler) but isn't allowed to perform this operation on this
// resource. Mapped to 403 by ErrorHandlingMiddleware.
public class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException(string message) : base(message)
    {
    }
}
