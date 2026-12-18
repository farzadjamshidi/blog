using Blog.DAL;
using Blog.Domain.Aggregates.UserProfileAggregate;
using Blog.Domain.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Blog.Application.Identity.External;

// Claims taken from a validated external (Keycloak) token.
public sealed record ExternalIdentity(
    string Provider, string Subject, string? Email, bool EmailVerified, string? GivenName, string? FamilyName);

public sealed record LinkedUser(string IdentityId, Guid UserProfileId);

public sealed record ProvisioningResult(LinkedUser? User, string? Error)
{
    public static ProvisioningResult Ok(LinkedUser user) => new(user, null);
    public static ProvisioningResult Refused(string error) => new(null, error);
}

public interface IExternalUserProvisioner
{
    Task<ProvisioningResult> ProvisionAsync(ExternalIdentity external, CancellationToken ct = default);
}

// Maps an external account to a local user: find by login, else link by verified email, else create (JIT).
public class ExternalUserProvisioner : IExternalUserProvisioner
{
    private readonly DataContext _ctx;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly ILogger<ExternalUserProvisioner> _logger;

    public ExternalUserProvisioner(DataContext ctx, UserManager<IdentityUser> userManager,
        ILogger<ExternalUserProvisioner> logger)
    {
        _ctx = ctx;
        _userManager = userManager;
        _logger = logger;
    }

    public async Task<ProvisioningResult> ProvisionAsync(ExternalIdentity external, CancellationToken ct = default)
    {
        // 1. Already linked.
        var linked = await FindLinkedAsync(external, ct);
        if (linked != null) return ProvisioningResult.Ok(linked);

        if (string.IsNullOrWhiteSpace(external.Email))
            return Refuse(external, "Token has no email claim.");

        // 2. Existing local user with the same email: link only if the IdP verified the email.
        var existing = await _userManager.FindByEmailAsync(external.Email);
        if (existing != null)
        {
            if (!external.EmailVerified)
                return Refuse(external, "Email is not verified; cannot link to an existing account.");

            return await LinkExistingAsync(existing, external, ct);
        }

        // 3. New user.
        return await CreateAsync(external, ct);
    }

    private async Task<ProvisioningResult> LinkExistingAsync(IdentityUser user, ExternalIdentity external,
        CancellationToken ct)
    {
        try
        {
            var added = await _userManager.AddLoginAsync(user, LoginInfo(external));
            if (added.Succeeded)
            {
                var profileId = await ProfileIdAsync(user.Id, ct);
                if (profileId == null) return Refuse(external, "Linked user has no profile.");

                _logger.LogInformation("Linked {Provider} subject {Subject} to existing user {IdentityId}",
                    external.Provider, external.Subject, user.Id);
                return ProvisioningResult.Ok(new LinkedUser(user.Id, profileId.Value));
            }
        }
        catch (DbUpdateException)
        {
            // A parallel request linked it first.
        }

        return await RetryAfterRaceAsync(external, ct);
    }

    private async Task<ProvisioningResult> CreateAsync(ExternalIdentity external, CancellationToken ct)
    {
        await using var transaction = await _ctx.Database.BeginTransactionAsync(ct);
        try
        {
            // No password: this user can only sign in through the IdP.
            var user = new IdentityUser
            {
                UserName = external.Email,
                Email = external.Email,
                EmailConfirmed = external.EmailVerified
            };

            if (!(await _userManager.CreateAsync(user)).Succeeded
                || !(await _userManager.AddLoginAsync(user, LoginInfo(external))).Succeeded
                || !(await _userManager.AddToRoleAsync(user, Roles.Author)).Succeeded)
            {
                await transaction.RollbackAsync(ct);
                return await RetryAfterRaceAsync(external, ct);
            }

            var basicInfo = BasicInfo.CreateBasicInfo(
                external.GivenName, external.FamilyName, external.Email, null, null, null);
            var profile = Domain.Aggregates.UserProfileAggregate.UserProfile.CreateUserProfile(user.Id, basicInfo);
            _ctx.UserProfiles.Add(profile);
            await _ctx.SaveChangesAsync(ct);

            await transaction.CommitAsync(ct);

            _logger.LogInformation("Provisioned user {IdentityId} for {Provider} subject {Subject}",
                user.Id, external.Provider, external.Subject);
            return ProvisioningResult.Ok(new LinkedUser(user.Id, profile.Id));
        }
        catch (DbUpdateException)
        {
            // Unique key hit: a parallel request created the user first.
            await transaction.RollbackAsync(ct);
            return await RetryAfterRaceAsync(external, ct);
        }
    }

    // After a lost race, drop the failed inserts and read what the winner wrote.
    private async Task<ProvisioningResult> RetryAfterRaceAsync(ExternalIdentity external, CancellationToken ct)
    {
        _ctx.ChangeTracker.Clear();
        var linked = await FindLinkedAsync(external, ct);
        return linked != null
            ? ProvisioningResult.Ok(linked)
            : Refuse(external, "Could not create or link the local user.");
    }

    private async Task<LinkedUser?> FindLinkedAsync(ExternalIdentity external, CancellationToken ct)
    {
        var user = await _userManager.FindByLoginAsync(external.Provider, external.Subject);
        if (user == null) return null;

        var profileId = await ProfileIdAsync(user.Id, ct);
        return profileId == null ? null : new LinkedUser(user.Id, profileId.Value);
    }

    private Task<Guid?> ProfileIdAsync(string identityId, CancellationToken ct)
        => _ctx.UserProfiles
            .Where(p => p.IdentityId == identityId)
            .Select(p => (Guid?)p.Id)
            .FirstOrDefaultAsync(ct);

    private static UserLoginInfo LoginInfo(ExternalIdentity external)
        => new(external.Provider, external.Subject, external.Provider);

    private ProvisioningResult Refuse(ExternalIdentity external, string reason)
    {
        _logger.LogWarning("Refused {Provider} subject {Subject}: {Reason}",
            external.Provider, external.Subject, reason);
        return ProvisioningResult.Refused(reason);
    }
}
