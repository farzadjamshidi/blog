using Blog.API.Authorization;
using Blog.Application.Notifications;
using Blog.Contracts;
using Blog.DAL;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Blog.API.Notifications;

// Replaces SignalRNotificationService — PostController still depends only
// on INotificationService, the same Strategy-pattern shape as
// ICacheService/DistributedCacheService. Delivery now crosses a real
// process boundary to blog-notifications instead of an in-process
// SignalR call.
public class MessageBusNotificationService(IPublishEndpoint publishEndpoint, DataContext ctx) : INotificationService
{
    public async Task NotifyNewCommentAsync(
        Guid recipientUserProfileId,
        Guid postId,
        string commentText,
        CancellationToken cancellationToken = default)
    {
        // Keycloak users are reached by sub in blog-notifications (it has no DB to map sub → profile).
        var recipientSubject = await (
                from profile in ctx.UserProfiles
                join login in ctx.UserLogins on profile.IdentityId equals login.UserId
                where profile.Id == recipientUserProfileId && login.LoginProvider == KeycloakUserLinker.Provider
                select login.ProviderKey)
            .FirstOrDefaultAsync(cancellationToken);

        await publishEndpoint.Publish(
            new NewCommentNotification(recipientUserProfileId, postId, commentText, recipientSubject),
            cancellationToken);
    }
}
