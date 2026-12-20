namespace DroneAid.Barcelona.Api.Models;

public static class AuthAuditEventTypes
{
    public const string LoginSucceeded = "LoginSucceeded";
    public const string LoginFailed = "LoginFailed";

    /// <summary>The attempt that made the account lock.</summary>
    public const string LockedOut = "LockedOut";

    /// <summary>An attempt on an account that was already locked (the password is not even checked).</summary>
    public const string LoginBlocked = "LoginBlocked";

    public const string Logout = "Logout";
    public const string PasswordChanged = "PasswordChanged";
    public const string UserCreated = "UserCreated";
    public const string UserUpdated = "UserUpdated";
    public const string PasswordReset = "PasswordReset";
    public const string DonorLinkCreated = "DonorLinkCreated";
    public const string DonorLinkRenewed = "DonorLinkRenewed";
    public const string DonorLinkRevoked = "DonorLinkRevoked";
    public const string DonorPasscodeChanged = "DonorPasscodeChanged";
    public const string DonorAccess = "DonorAccess";
    public const string DonorLinkBlocked = "DonorLinkBlocked";
}

/// <summary>
/// One sign-in related event. The typed user name is never stored (people mistype a password into it);
/// <see cref="UserId" /> is empty when the name matched no account.
/// </summary>
public sealed class AuthAuditEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public DateTimeOffset AtUtc { get; init; }

    public string Type { get; init; } = string.Empty;

    /// <summary>The account the event is about.</summary>
    public Guid? UserId { get; init; }

    /// <summary>For changes made by an administrator: who made them.</summary>
    public Guid? ActorUserId { get; init; }

    /// <summary>What changed (role, permissions, active flag). Never a password.</summary>
    public string? Detail { get; init; }
}
