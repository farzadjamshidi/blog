namespace Blog.API.Dtos.V1.UserProfile.Responses;

// What other users may see about a person (post authors, commenters).
// Deliberately an allow-list: a new field on UserProfile/BasicInfo stays
// private until it's added here on purpose. Never exposed: IdentityId,
// email, phone, date of birth.
//
// Same nested shape as before (UserProfile.BasicInfo.FirstName …) so
// blog-blazor's existing models keep deserializing unchanged.
public record PublicUserProfileDtoRes
{
    // Kept: PostController.SetCallerFlags compares it with the caller to
    // compute CanDelete.
    public Guid Id { get; set; }
    public PublicBasicInfoDtoRes BasicInfo { get; set; }
}

public record PublicBasicInfoDtoRes
{
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string CurrentCity { get; set; }
}
