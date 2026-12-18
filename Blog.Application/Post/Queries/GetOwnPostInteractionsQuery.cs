using Blog.Domain.Aggregates.PostAggregate;
using MediatR;

namespace Blog.Application.Post.Queries;

// One user's reactions on one post. Empty when there are none.
public class GetOwnPostInteractionsQuery : IRequest<IEnumerable<PostInteraction>>
{
    public Guid PostId { get; set; }
    public Guid UserProfileId { get; set; }
}
