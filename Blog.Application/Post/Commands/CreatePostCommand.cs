using Blog.Application.Authorization;
using Blog.Domain.Authorization;
using MediatR;

namespace Blog.Application.Post.Commands;

[RequiresPermission(Permissions.PostsCreate)]
public class CreatePostCommand : IRequest<Domain.Aggregates.PostAggregate.Post>
{ 
    public Guid UserProfileId { get; set; }
    public string Text { get; set; }
}