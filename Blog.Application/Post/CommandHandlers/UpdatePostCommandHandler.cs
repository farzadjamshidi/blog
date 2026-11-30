using Blog.Application.Exceptions;
using Blog.Application.Post;
using Blog.Application.Post.Commands;
using Blog.DAL;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Blog.Application.Post.CommandHandlers;

public class UpdatePostCommandHandler : IRequestHandler<UpdatePostCommand, Domain.Aggregates.PostAggregate.Post?>
{
    private readonly DataContext _ctx;
    private readonly IPostAuthorization _postAuthorization;

    public UpdatePostCommandHandler(DataContext ctx, IPostAuthorization postAuthorization)
    {
        _ctx = ctx;
        _postAuthorization = postAuthorization;
    }
    
    public async Task<Domain.Aggregates.PostAggregate.Post?> Handle(UpdatePostCommand request, CancellationToken cancellationToken)
    {
        var post = await _ctx.Posts.FirstOrDefaultAsync(post => post.Id == request.Id, cancellationToken);

        if (post == null)
        {
            return null;
        }

        // Resource-based check (author or moderator). Lives here, not in
        // the controller, so no caller can reach this operation without
        // passing it.
        if (!await _postAuthorization.CanModifyPostAsync(post.UserProfileId, cancellationToken))
        {
            throw new ForbiddenAccessException("Only the post's author or a moderator can edit it.");
        }
        
        post.UpdatePostText(request.Text);

        _ctx.Posts.Update(post);

        await _ctx.SaveChangesAsync(cancellationToken);

        return post;
    }
}