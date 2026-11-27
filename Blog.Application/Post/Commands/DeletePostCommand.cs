using Blog.Application.Authorization;
using Blog.Domain.Authorization;
using MediatR;

namespace Blog.Application.Post.Commands;

// Same reasoning as UpdatePostCommand.
[RequiresPermission(Permissions.PostsDelete, Permissions.PostsModerate)]
public class DeletePostCommand: IRequest<Domain.Aggregates.PostAggregate.Post?>
{
    public Guid Id { get; set; }
    public Guid UserProfileId { get; set; }
}