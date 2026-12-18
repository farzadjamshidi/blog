using Blog.Application.Post.Queries;
using Blog.DAL;
using Blog.Domain.Aggregates.PostAggregate;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Blog.Application.Post.QueryHandlers;

public class GetOwnPostInteractionsQueryHandler : IRequestHandler<GetOwnPostInteractionsQuery, IEnumerable<PostInteraction>>
{
    private readonly DataContext _ctx;

    public GetOwnPostInteractionsQueryHandler(DataContext ctx)
    {
        _ctx = ctx;
    }

    public async Task<IEnumerable<PostInteraction>> Handle(GetOwnPostInteractionsQuery request, CancellationToken cancellationToken)
    {
        return await _ctx.Set<PostInteraction>()
            .AsNoTracking()
            .Where(ia => ia.PostId == request.PostId && ia.UserProfileId == request.UserProfileId)
            .OrderBy(ia => ia.Type)
            .ToListAsync(cancellationToken);
    }
}
