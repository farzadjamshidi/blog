using Blog.Application.Exceptions;
using Blog.Application.Post.Commands;
using Blog.DAL;
using Blog.Domain.Aggregates.PostAggregate;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Blog.Application.Post.CommandHandlers;

public class DeletePostInteractionCommandHandler: IRequestHandler<DeletePostInteractionCommand, PostInteraction?>
{
    private readonly DataContext _ctx;
    private readonly IPostAuthorization _postAuthorization;
    
    public DeletePostInteractionCommandHandler(DataContext ctx, IPostAuthorization postAuthorization)
    {
        _ctx = ctx;
        _postAuthorization = postAuthorization;
    }
    
    // Returns null when the post or the reaction (on that post) doesn't exist.
    public async Task<PostInteraction?> Handle(DeletePostInteractionCommand request, CancellationToken cancellationToken)
    {
        var post = await _ctx.Posts
            .Include(post => post.Interactions.Where(ia => ia.Id == request.InteractionId))
            .FirstOrDefaultAsync(post => post.Id == request.PostId, cancellationToken);

        var interaction = post?.Interactions.FirstOrDefault(ia => ia.Id == request.InteractionId);

        if (post == null || interaction == null)
        {
            return null;
        }

        if (!_postAuthorization.CanRemoveInteraction(interaction.UserProfileId))
        {
            throw new ForbiddenAccessException("Only the reaction's owner can remove it.");
        }

        // No Posts.Update(post): it would rewrite the whole post row and
        // could undo a parallel edit.
        post.RemoveInteraction(interaction);

        try
        {
            await _ctx.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A parallel request removed it first.
            return null;
        }

        return interaction;
    }
}
