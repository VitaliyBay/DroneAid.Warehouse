using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DroneAid.Barcelona.Api.Security;

public sealed record SignInResult(AppUser? User, string? Token)
{
    public bool Succeeded => User is not null;
}

/// <summary>
/// Checks a user name and password. Every failure looks the same to the caller (and takes about as long), so the
/// answer never tells whether the name exists, is locked or is deactivated.
/// </summary>
public sealed class SignInService(
    DroneAidDbContext database,
    SessionService sessions,
    IOptions<AuthOptions> options,
    TimeProvider clock,
    ILogger<SignInService> logger)
{
    private static readonly Lazy<PasswordHash> Decoy = new(() => PasswordHasher.CreateHash("decoy-password-for-timing"));

    public async Task<SignInResult> SignInAsync(string userName, string password, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = clock.GetUtcNow();
        var normalizedUserName = userName.Trim().ToUpperInvariant();
        var user = await database.Users.SingleOrDefaultAsync(
            item => item.NormalizedUserName == normalizedUserName,
            cancellationToken);

        if (user is null)
        {
            PasswordHasher.Verify(password, Decoy.Value.Hash, Decoy.Value.Salt); // the same work as a real check
            await RecordAsync(AuthAuditEventTypes.LoginFailed, null, cancellationToken);
            logger.LogWarning("A sign-in attempt failed");
            return new SignInResult(null, null);
        }

        if (user.LockoutEndUtc is { } lockedUntil && lockedUntil > now)
        {
            PasswordHasher.Verify(password, Decoy.Value.Hash, Decoy.Value.Salt);
            await RecordAsync(AuthAuditEventTypes.LoginBlocked, user.Id, cancellationToken);
            logger.LogWarning("A sign-in attempt was refused for locked account {UserId}", user.Id);
            return new SignInResult(null, null);
        }

        if (!PasswordHasher.Verify(password, user.PasswordHash, user.PasswordSalt))
        {
            user.FailedLoginCount++;
            var locks = user.FailedLoginCount >= settings.MaxFailedAttempts;
            if (locks)
            {
                user.LockoutEndUtc = now + settings.LockoutDuration;
                user.FailedLoginCount = 0;
            }

            await RecordAsync(locks ? AuthAuditEventTypes.LockedOut : AuthAuditEventTypes.LoginFailed, user.Id, cancellationToken);
            if (locks)
            {
                logger.LogWarning("Account {UserId} was locked after repeated failed sign-ins", user.Id);
            }
            else
            {
                logger.LogWarning("A sign-in attempt failed for account {UserId}", user.Id);
            }
            return new SignInResult(null, null);
        }

        if (!user.IsActive)
        {
            await RecordAsync(AuthAuditEventTypes.LoginFailed, user.Id, cancellationToken);
            logger.LogWarning("A sign-in attempt was refused for deactivated account {UserId}", user.Id);
            return new SignInResult(null, null);
        }

        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        await RecordAsync(AuthAuditEventTypes.LoginSucceeded, user.Id, cancellationToken, save: false);
        var token = await sessions.CreateAsync(user, cancellationToken); // saves the changes above as well
        logger.LogInformation("User {UserId} signed in", user.Id);
        return new SignInResult(user, token);
    }

    public Task RecordLogoutAsync(Guid userId, CancellationToken cancellationToken) =>
        RecordAsync(AuthAuditEventTypes.Logout, userId, cancellationToken);

    private async Task RecordAsync(string type, Guid? userId, CancellationToken cancellationToken, bool save = true)
    {
        database.AuthAuditEvents.Add(new AuthAuditEvent { AtUtc = clock.GetUtcNow(), Type = type, UserId = userId });
        if (save)
        {
            await database.SaveChangesAsync(cancellationToken);
        }
    }
}
