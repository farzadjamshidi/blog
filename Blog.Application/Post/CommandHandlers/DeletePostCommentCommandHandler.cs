using Blog.Application.Exceptions;
using Blog.Application.Post.Commands;
using Blog.DAL;
using Blog.Domain.Aggregates.PostAggregate;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Blog.Application.Post.CommandHandlers;

// No [RequiresPermission] on the command
public class DeletePostCommentCommandHandler: IRequestHandler<DeletePostCommentCommand, PostComment?>
{
    private readonly DataContext _ctx;
    private readonly IPostAuthorization _postAuthorization;

    public DeletePostCommentCommandHandler(DataContext ctx, IPostAuthorization postAuthorization)
    {
        _ctx = ctx;
        _postAuthorization = postAuthorization;
    }

    // Returns null when the post or the comment (on that post) doesn't exist.
    public async Task<PostComment?> Handle(DeletePostCommentCommand request, CancellationToken cancellationToken)
    {
        var post = await _ctx.Posts
            .Include(post => post.Comments.Where(c => c.Id == request.CommentId))
            .FirstOrDefaultAsync(post => post.Id == request.PostId, cancellationToken);

        var comment = post?.Comments.FirstOrDefault(c => c.Id == request.CommentId);

        // Used to fall through to RemoveComment(null) + SaveChanges.
        if (post == null || comment == null)
        {
            return null;
        }

        if (!await _postAuthorization.CanDeleteCommentAsync(comment.UserProfileId, post.UserProfileId, cancellationToken))
        {
            throw new ForbiddenAccessException(
                "Only the comment's author, the post's author or a moderator can delete it.");
        }

        post.RemoveComment(comment);

        _ctx.Posts.Update(post);
        await _ctx.SaveChangesAsync(cancellationToken);

        return comment;
    }
}
