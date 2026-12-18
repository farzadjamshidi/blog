using AutoMapper;
using Blog.API.Dtos.V1.Post.Requests;
using Blog.API.Dtos.V1.Post.Responses;
using Blog.Api.Extensions;
using Blog.Application.Caching;
using Blog.Application.Notifications;
using Blog.Application.Post;
using Blog.Application.Post.Commands;
using Blog.Application.Post.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Blog.API.Controllers.V1;

[ApiVersion("1.0")]
[ApiController]
[Route(Routes.Base)]
[Authorize()]
public class PostController : ControllerBase
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    private readonly IMapper _mapper;
    private readonly IMediator _mediator;
    private readonly ICacheService _cacheService;
    private readonly INotificationService _notificationService;
    private readonly IPostAuthorization _postAuthorization;

    public PostController(
        IMapper mapper,
        IMediator mediator,
        ICacheService cacheService,
        INotificationService notificationService,
        IPostAuthorization postAuthorization
        )
    {
        _mapper = mapper;
        _mediator = mediator;
        _cacheService = cacheService;
        _notificationService = notificationService;
        _postAuthorization = postAuthorization;
    }

    // The response contains the post's comments and interaction counts, so
    // every action that changes the post, its comments or its interactions
    // removes this entry. A read that overlaps such a write can still cache
    // the old state; the 30s TTL bounds that staleness.
    private static string CacheKey(Guid id) => $"post:{id}";

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var postsQuery = new GetAllPostQuery();
        var posts = await _mediator.Send(postsQuery);
        var response = _mapper.Map<List<CreatePostDtoRes>>(posts);
        return Ok(response);
    }

    // Same job as GetAll() above (list all posts), via Dapper + raw SQL
    // instead of EF Core + LINQ
    // Returns PostSummaryDapperDto directly, skipping the API-DTO/AutoMapper
    // hop GetAll() uses, since this is a small comparison endpoint.
    [HttpGet]
    [Route(Routes.Post.DapperSummary)]
    public async Task<IActionResult> GetAllDapper()
    {
        var posts = await _mediator.Send(new GetAllPostsDapperQuery());
        return Ok(posts);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePostDtoReq createPostDtoReq)
    {
        var postCommand = new CreatePostCommand
        {
            UserProfileId = HttpContext.GetUserProfileIdClaimValue(),
            Text = createPostDtoReq.Text
        };

        var post = await _mediator.Send(postCommand);

        var response = _mapper.Map<CreatePostDtoRes>(post);

        return CreatedAtAction(nameof(GetById), new {id = post.Id}, response);
    }

    // [MapToApiVersion("2.0")] we prefer to not use this approach to have a cleaner code.
    [HttpGet]
    [Route(Routes.Post.Entity)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var cached = await _cacheService.GetAsync<GetPostByIdDtoRes>(CacheKey(id), cancellationToken);
        if (cached != null)
        {
            await SetCallerValuesAsync(cached, cancellationToken);
            return Ok(cached);
        }

        var postQuery = new GetPostQuery()
        {
            Id = id
        };

        var post = await _mediator.Send(postQuery, cancellationToken);

        if (post == null)
        {
            return NotFound("Post not found");
        }

        var response = _mapper.Map<GetPostByIdDtoRes>(post);

        // Cache first, per-caller values after: the cached entry is shared by
        // every user, so it must never contain one caller's CanDelete or
        // OwnInteractions.
        await _cacheService.SetAsync(CacheKey(id), response, CacheDuration, cancellationToken);
        await SetCallerValuesAsync(response, cancellationToken);

        return Ok(response);
    }

    private async Task SetCallerValuesAsync(GetPostByIdDtoRes response, CancellationToken cancellationToken)
    {
        response.CanDelete = await _postAuthorization.CanModifyPostAsync(
            response.UserProfile.Id, cancellationToken);

        foreach (var comment in response.Comments)
        {
            comment.CanDelete = await _postAuthorization.CanDeleteCommentAsync(
                comment.UserProfile.Id, response.UserProfile.Id, cancellationToken);
        }

        var ownInteractions = await _mediator.Send(new GetOwnPostInteractionsQuery
        {
            PostId = response.Id,
            UserProfileId = HttpContext.GetUserProfileIdClaimValue()
        }, cancellationToken);

        response.OwnInteractions = _mapper.Map<List<CreatePostInteractionDtoRes>>(ownInteractions);
    }

    [HttpPatch]
    [Route(Routes.Post.Entity)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePostDtoReq updatePostDtoReq, CancellationToken cancellationToken)
    {
        var updatePostCommand = _mapper.Map<UpdatePostCommand>(updatePostDtoReq);
        updatePostCommand.Id = id;

        var updatedPost = await _mediator.Send(updatePostCommand, cancellationToken);

        if (updatedPost == null)
        {
            return NotFound("Post not found");
        }

        await _cacheService.RemoveAsync(CacheKey(id), cancellationToken);

        return NoContent();
    }
    
    [HttpDelete]
    [Route(Routes.Post.Entity)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var deletePostCommand = new DeletePostCommand()
        {
            Id = id
        };

        var deletedPost = await _mediator.Send(deletePostCommand, cancellationToken);

        if (deletedPost == null)
        {
            return NotFound("Post not found");
        }

        await _cacheService.RemoveAsync(CacheKey(id), cancellationToken);

        return NoContent();
    }

    [HttpGet]
    [Route(Routes.Post.Comment)]
    public async Task<IActionResult> GetAllComments(Guid id, CancellationToken cancellationToken)
    {
        var postCommentsQuery = new GetAllPostCommentQuery()
        {
            PostId = id
        };

        var postComments = await _mediator.Send(postCommentsQuery, cancellationToken);

        if (postComments == null)
        {
            return NotFound("Post not found");
        }

        var response = _mapper.Map<List<CreatePostCommentDtoRes>>(postComments);

        return Ok(response);
    }

    [HttpPost]
    [Route(Routes.Post.Comment)]
    public async Task<IActionResult> CreateComment(
        Guid id, [FromBody] CreatePostCommentDtoReq createPostCommentDtoReq, CancellationToken cancellationToken)
    {
        var createPostCommentCommand = new CreatePostCommentCommand()
        {
            PostId = id,
            UserProfileId = HttpContext.GetUserProfileIdClaimValue(),
            Text = createPostCommentDtoReq.Text
        };

        var result = await _mediator.Send(createPostCommentCommand, cancellationToken);

        if (result == null)
        {
            return NotFound("Post not found");
        }

        var response = _mapper.Map<CreatePostCommentDtoRes>(result.Comment);

        // A live push (below) makes serving a stale cached GetById response
        // right after this a self-inflicted contradiction — close that gap
        // here, same as the invalidation Update/Delete already do.
        await _cacheService.RemoveAsync(CacheKey(id), cancellationToken);

        // Don't notify authors about their own comments on their own post.
        if (result.PostAuthorUserProfileId != createPostCommentCommand.UserProfileId)
        {
            await _notificationService.NotifyNewCommentAsync(
                result.PostAuthorUserProfileId, id, response.Text, cancellationToken);
        }

        return Ok(response);
    }
    
    [HttpDelete]
    [Route(Routes.Post.CommentEntity)]
    public async Task<IActionResult> DeleteComment(Guid id, Guid commentId, 
        CancellationToken cancellationToken)
    {
        var deletePostCommentCommand = new DeletePostCommentCommand()
        {
            PostId = id,
            CommentId = commentId
        };
        
        var deletedPostComment = await _mediator.Send(deletePostCommentCommand, cancellationToken);

        if (deletedPostComment == null)
        {
            return NotFound("Comment not found");
        }

        // The cached GET post response includes its comments; without
        // this the deleted comment could still be served for up to the
        // cache TTL (same invalidation CreateComment already does).
        await _cacheService.RemoveAsync(CacheKey(id), cancellationToken);

        return NoContent();
    }

    [HttpGet]
    [Route(Routes.Post.Interaction)]
    public async Task<IActionResult> GetAllInteractions(Guid id, CancellationToken cancellationToken)
    {
        var postInteractionsQuery = new GetAllPostInteractionsQuery()
        {
            PostId = id
        };
        
        var postInteractions = await _mediator.Send(postInteractionsQuery, cancellationToken);

        if (postInteractions == null)
        {
            return NotFound("Post not found");
        }

        var response = _mapper.Map<List<CreatePostInteractionDtoRes>>(postInteractions);

        return Ok(response);
    }
    
    [HttpPost]
    [Route(Routes.Post.Interaction)]
    public async Task<IActionResult> CreateInteraction(
        Guid id, [FromBody] CreatePostInteractionDtoReq createPostInteractionDtoReq, CancellationToken cancellationToken)
    {
        var createPostInteractionCommand = new CreatePostInteractionCommand()
        {
            PostId = id,
            UserProfileId = HttpContext.GetUserProfileIdClaimValue(),
            Type = createPostInteractionDtoReq.Type
        };

        var postInteraction = await _mediator.Send(createPostInteractionCommand, cancellationToken);
        
        if (postInteraction == null)
        {
            return NotFound("Post not found");
        }

        var response = _mapper.Map<CreatePostInteractionDtoRes>(postInteraction);

        // The cached GET post response includes the counts and the score.
        await _cacheService.RemoveAsync(CacheKey(id), cancellationToken);

        return Ok(response);
    }
    
    [HttpDelete]
    [Route(Routes.Post.InteractionEntity)]
    public async Task<IActionResult> DeleteInteraction(Guid id, Guid interactionId, 
        CancellationToken cancellationToken)
    {
        var deletePostInteractionCommand = new DeletePostInteractionCommand()
        {
            PostId = id,
            InteractionId = interactionId
        };
        
        var deletedPostInteraction = await _mediator.Send(deletePostInteractionCommand, cancellationToken);

        if (deletedPostInteraction == null)
        {
            return NotFound("Interaction not found");
        }

        await _cacheService.RemoveAsync(CacheKey(id), cancellationToken);

        return NoContent();
    }
}