namespace Blog.Domain.Aggregates.PostAggregate;

public class PostInteraction
{
    private PostInteraction()
    {
        
    }
    public Guid Id { get; private set; }
    public Guid PostId { get; private set; }

    // The owner. No navigation property, so loading a reaction never
    // exposes who made it.
    public Guid UserProfileId { get; private set; }
    public InteractionType Type { get; private set; }

    public static PostInteraction CreatePostInteraction(Guid postId, Guid userProfileId, InteractionType type)
    {
        return new PostInteraction()
        {
            PostId = postId,
            UserProfileId = userProfileId,
            Type = type
        };
    }
}