using Blog.Application.Authorization;
using Blog.Domain.Authorization;
using MediatR;

namespace Blog.Application.Post.Commands;

// Moderate is accepted here so moderators can get past this coarse check;
[RequiresPermission(Permissions.PostsEdit, Permissions.PostsModerate)]
public class UpdatePostCommand: IRequest<Domain.Aggregates.PostAggregate.Post?>
{
    public Guid Id { get; set; }
    public Guid UserProfileId { get; set; }
    public string Text { get; set; }
}