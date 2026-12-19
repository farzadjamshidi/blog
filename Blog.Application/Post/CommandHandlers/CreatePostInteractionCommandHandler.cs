using Blog.Application.Post.Commands;
using Blog.DAL;
using Blog.Domain.Aggregates.PostAggregate;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Blog.Application.Post.CommandHandlers;

public class CreatePostInteractionCommandHandler: IRequestHandler<CreatePostInteractionCommand, PostInteraction?>
{
    private readonly DataContext _ctx;
    
    public CreatePostInteractionCommandHandler(DataContext ctx)
    {
        _ctx = ctx;
    }
    
    // Returns null when the post doesn't exist. A repeated add returns the
    // existing reaction.
    public async Task<PostInteraction?> Handle(CreatePostInteractionCommand request, CancellationToken cancellationToken)
    {
        var post = await _ctx.Posts.FirstOrDefaultAsync(post => post.Id == request.PostId, cancellationToken);

        if (post == null)
        {
            return null;
        }

        var existing = await FindExistingAsync(request, cancellationToken);

        if (existing != null)
        {
            return existing;
        }

        var interaction = PostInteraction.CreatePostInteraction(request.PostId, request.UserProfileId, request.Type);

        // No Posts.Update(post): it would rewrite the whole post row and
        // could undo a parallel edit.
        post.AddInteraction(interaction);

        try
        {
            await _ctx.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Unique index hit: a parallel request saved the same reaction
            // first. Drop the failed insert and return the winner's row.
            _ctx.ChangeTracker.Clear();
            existing = await FindExistingAsync(request, cancellationToken);

            if (existing != null)
            {
                return existing;
            }

            // Foreign key hit: the post was deleted in the meantime.
            if (!await _ctx.Posts.AnyAsync(post => post.Id == request.PostId, cancellationToken))
            {
                return null;
            }

            throw;
        }

        return interaction;
    }

    private Task<PostInteraction?> FindExistingAsync(CreatePostInteractionCommand request, CancellationToken cancellationToken)
        => _ctx.Set<PostInteraction>().FirstOrDefaultAsync(
            ia => ia.PostId == request.PostId
                  && ia.UserProfileId == request.UserProfileId
                  && ia.Type == request.Type,
            cancellationToken);
}
