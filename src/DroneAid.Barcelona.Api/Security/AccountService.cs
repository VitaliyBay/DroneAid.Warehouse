using System.Text.RegularExpressions;
using DroneAid.Barcelona.Api.Contracts;
using DroneAid.Barcelona.Api.Contracts.Users;
using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DroneAid.Barcelona.Api.Security;

public sealed record AccountResult<T>(T? Value, int Status, ApiError? Error)
{
    public bool Succeeded => Error is null;
}

public static class AccountResult
{
    public static AccountResult<T> Ok<T>(T value) => new(value, StatusCodes.Status200OK, null);

    public static AccountResult<T> Fail<T>(int status, string code, string message, object? args = null) =>
        new(default, status, new ApiError(code, message, args));
}

/// <summary>Creating, changing and resetting accounts, and changing one's own password. Every change is audited.</summary>
public sealed partial class AccountService(DroneAidDbContext database, TimeProvider clock)
{
    [GeneratedRegex("^[A-Za-z0-9._@+-]{3,100}$")]
    private static partial Regex UserNamePattern();

    public static UserResponse ToResponse(AppUser user, DateTimeOffset now) => new(
        user.Id,
        user.UserName,
        user.Role,
        user.IsActive,
        user.MustChangePassword,
        user.LockoutEndUtc > now ? user.LockoutEndUtc : null,
        user.ExtraPermissions.Order(StringComparer.Ordinal).ToList(),
        user.RemovedPermissions.Order(StringComparer.Ordinal).ToList(),
        Roles.Effective(user.Role, user.ExtraPermissions, user.RemovedPermissions),
        user.CreatedAtUtc);

    public async Task<IReadOnlyList<UserResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var users = await database.Users.AsNoTracking().ToListAsync(cancellationToken);
        return users.OrderBy(user => user.UserName, StringComparer.OrdinalIgnoreCase).Select(user => ToResponse(user, now)).ToList();
    }

    public async Task<AccountResult<UserWithTemporaryPasswordResponse>> CreateAsync(
        Guid actorId, string userName, string role, CancellationToken cancellationToken)
    {
        userName = userName.Trim();
        if (!UserNamePattern().IsMatch(userName))
        {
            return AccountResult.Fail<UserWithTemporaryPasswordResponse>(
                StatusCodes.Status400BadRequest, "user.userNameInvalid", "The user name must be 3 to 100 letters, digits or . _ @ + -.");
        }

        if (!Roles.IsKnown(role))
        {
            return AccountResult.Fail<UserWithTemporaryPasswordResponse>(StatusCodes.Status400BadRequest, "user.roleInvalid", "That role does not exist.");
        }

        var normalized = userName.ToUpperInvariant();
        if (await database.Users.AnyAsync(user => user.NormalizedUserName == normalized, cancellationToken))
        {
            return AccountResult.Fail<UserWithTemporaryPasswordResponse>(StatusCodes.Status409Conflict, "user.exists", "An account with this user name already exists.");
        }

        var temporary = PasswordPolicy.GenerateTemporaryPassword();
        var hash = PasswordHasher.CreateHash(temporary);
        var user = new AppUser
        {
            UserName = userName,
            NormalizedUserName = normalized,
            PasswordHash = hash.Hash,
            PasswordSalt = hash.Salt,
            Role = role,
            MustChangePassword = true,
            CreatedAtUtc = clock.GetUtcNow()
        };
        database.Users.Add(user);
        Audit(AuthAuditEventTypes.UserCreated, user.Id, actorId, $"role {role}");
        await database.SaveChangesAsync(cancellationToken);
        return AccountResult.Ok(
            new UserWithTemporaryPasswordResponse(ToResponse(user, clock.GetUtcNow()), temporary));
    }

    public async Task<AccountResult<UserResponse>> UpdateAsync(
        Guid actorId, Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await database.Users.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (user is null)
        {
            return AccountResult.Fail<UserResponse>(StatusCodes.Status404NotFound, "user.notFound", "The account could not be found.");
        }

        if (!Roles.IsKnown(request.Role))
        {
            return AccountResult.Fail<UserResponse>(StatusCodes.Status400BadRequest, "user.roleInvalid", "That role does not exist.");
        }

        var extra = request.ExtraPermissions.Distinct(StringComparer.Ordinal).ToList();
        var removed = request.RemovedPermissions.Distinct(StringComparer.Ordinal).ToList();
        if (extra.Concat(removed).Any(permission => !Permissions.All.Contains(permission)))
        {
            return AccountResult.Fail<UserResponse>(StatusCodes.Status400BadRequest, "user.permissionInvalid", "One of the permissions does not exist.");
        }

        if (request.Role == Roles.SuperAdmin)
        {
            extra = [];
            removed = []; // a super administrator always has everything
        }
        else
        {
            var inRole = Roles.PermissionsOf(request.Role);
            extra = extra.Where(permission => !inRole.Contains(permission)).ToList(); // already granted by the role
            removed = removed.Where(inRole.Contains).ToList(); // nothing to take away
        }

        var losesSuperAdmin = user.Role == Roles.SuperAdmin && (request.Role != Roles.SuperAdmin || !request.IsActive);
        if (losesSuperAdmin)
        {
            if (user.Id == actorId)
            {
                return AccountResult.Fail<UserResponse>(
                    StatusCodes.Status409Conflict, "user.selfLockout", "You cannot deactivate or demote your own account.");
            }

            var others = await database.Users.CountAsync(
                item => item.Id != user.Id && item.IsActive && item.Role == Roles.SuperAdmin, cancellationToken);
            if (others == 0)
            {
                return AccountResult.Fail<UserResponse>(
                    StatusCodes.Status409Conflict, "user.lastSuperAdmin", "There must be at least one active super administrator.");
            }
        }

        var changes = new List<string>();
        if (user.Role != request.Role)
        {
            changes.Add($"role {user.Role} to {request.Role}");
        }

        if (user.IsActive != request.IsActive)
        {
            changes.Add(request.IsActive ? "activated" : "deactivated");
        }

        if (!user.ExtraPermissions.Order().SequenceEqual(extra.Order()) || !user.RemovedPermissions.Order().SequenceEqual(removed.Order()))
        {
            changes.Add($"permissions +[{string.Join(",", extra.Order())}] -[{string.Join(",", removed.Order())}]");
        }

        user.Role = request.Role;
        user.IsActive = request.IsActive;
        user.ExtraPermissions = extra;
        user.RemovedPermissions = removed;
        user.ConcurrencyStamp = Guid.NewGuid();
        if (changes.Count > 0)
        {
            Audit(AuthAuditEventTypes.UserUpdated, user.Id, actorId, string.Join("; ", changes));
        }

        await database.SaveChangesAsync(cancellationToken);
        return AccountResult.Ok(ToResponse(user, clock.GetUtcNow()));
    }

    /// <summary>A new temporary password. It also unlocks the account and signs the person out everywhere.</summary>
    public async Task<AccountResult<UserWithTemporaryPasswordResponse>> ResetPasswordAsync(
        Guid actorId, Guid id, CancellationToken cancellationToken)
    {
        var user = await database.Users.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (user is null)
        {
            return AccountResult.Fail<UserWithTemporaryPasswordResponse>(StatusCodes.Status404NotFound, "user.notFound", "The account could not be found.");
        }

        if (user.Id == actorId)
        {
            return AccountResult.Fail<UserWithTemporaryPasswordResponse>(
                StatusCodes.Status409Conflict, "user.selfReset", "Change your own password from the change-password page.");
        }

        var temporary = PasswordPolicy.GenerateTemporaryPassword();
        SetPassword(user, temporary, mustChange: true);
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        database.UserSessions.RemoveRange(await database.UserSessions.Where(session => session.UserId == user.Id).ToListAsync(cancellationToken));
        Audit(AuthAuditEventTypes.PasswordReset, user.Id, actorId, null);
        await database.SaveChangesAsync(cancellationToken);
        return AccountResult.Ok(
            new UserWithTemporaryPasswordResponse(ToResponse(user, clock.GetUtcNow()), temporary));
    }

    /// <summary>A person changes their own password. Their other sessions end; the one they are using stays.</summary>
    public async Task<AccountResult<bool>> ChangePasswordAsync(
        Guid userId, string? currentSessionTokenHash, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var user = await database.Users.SingleAsync(item => item.Id == userId, cancellationToken);
        if (!PasswordHasher.Verify(currentPassword, user.PasswordHash, user.PasswordSalt))
        {
            return AccountResult.Fail<bool>(StatusCodes.Status400BadRequest, "auth.currentPasswordWrong", "The current password is not correct.");
        }

        if (newPassword.Length < PasswordPolicy.MinimumLength)
        {
            return AccountResult.Fail<bool>(
                StatusCodes.Status400BadRequest, "auth.passwordTooShort", "The new password is too short.", new { minimum = PasswordPolicy.MinimumLength });
        }

        if (newPassword == currentPassword)
        {
            return AccountResult.Fail<bool>(StatusCodes.Status400BadRequest, "auth.passwordUnchanged", "Choose a password that is different from the current one.");
        }

        SetPassword(user, newPassword, mustChange: false);
        var others = await database.UserSessions
            .Where(session => session.UserId == userId && session.TokenHash != currentSessionTokenHash)
            .ToListAsync(cancellationToken);
        database.UserSessions.RemoveRange(others);
        Audit(AuthAuditEventTypes.PasswordChanged, userId, userId, null);
        await database.SaveChangesAsync(cancellationToken);
        return AccountResult.Ok(true);
    }

    private static void SetPassword(AppUser user, string password, bool mustChange)
    {
        var hash = PasswordHasher.CreateHash(password);
        user.PasswordHash = hash.Hash;
        user.PasswordSalt = hash.Salt;
        user.MustChangePassword = mustChange;
        user.ConcurrencyStamp = Guid.NewGuid();
    }

    private void Audit(string type, Guid userId, Guid actorId, string? detail) =>
        database.AuthAuditEvents.Add(new AuthAuditEvent
        {
            AtUtc = clock.GetUtcNow(),
            Type = type,
            UserId = userId,
            ActorUserId = actorId,
            Detail = detail
        });
}
