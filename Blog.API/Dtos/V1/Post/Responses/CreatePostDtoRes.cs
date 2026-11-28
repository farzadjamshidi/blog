using Blog.API.Dtos.V1.UserProfile.Responses;

namespace Blog.API.Dtos.V1.Post.Responses;

public class CreatePostDtoRes
{
    public Guid Id { get; set; }
    // Public fields only — was the whole domain entity (IdentityId, email,
    // phone, date of birth).
    public PublicUserProfileDtoRes UserProfile { get; set; }
    public string Text { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}