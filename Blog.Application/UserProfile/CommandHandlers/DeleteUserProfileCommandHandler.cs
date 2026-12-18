using Blog.Application.UserProfile.Commands;
using Blog.DAL;
using Blog.Domain.Aggregates.PostAggregate;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Blog.Application.UserProfile.CommandHandlers;

public class DeleteUserProfileCommandHandler: IRequestHandler<DeleteUserProfileCommand, Domain.Aggregates.UserProfileAggregate.UserProfile?>
{
    private readonly DataContext _ctx;

    public DeleteUserProfileCommandHandler(DataContext ctx)
    {
        _ctx = ctx;
    }
    public async Task<Domain.Aggregates.UserProfileAggregate.UserProfile?> Handle(DeleteUserProfileCommand request, CancellationToken cancellationToken)
    {
        var userprofile = await _ctx.UserProfiles.FirstOrDefaultAsync(up => up.Id == request.Id, cancellationToken);

        if (userprofile == null)
        {
            return null;
        }
        
        await using var transaction = await _ctx.Database.BeginTransactionAsync(cancellationToken);

        // The PostComment → UserProfile FK is NoAction (see
        // PostCommentConfig), so this user's comments on *other* people's
        // posts must go first. Comments on their own posts would cascade
        // via Posts anyway; deleting them here too is harmless.
        await _ctx.Set<PostComment>()
            .Where(comment => comment.UserProfileId == userprofile.Id)
            .ExecuteDeleteAsync(cancellationToken);

        // Same for this user's reactions (see PostInteractionConfig).
        await _ctx.Set<PostInteraction>()
            .Where(interaction => interaction.UserProfileId == userprofile.Id)
            .ExecuteDeleteAsync(cancellationToken);

        _ctx.UserProfiles.Remove(userprofile);
        await _ctx.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        
        return userprofile;
    }
}