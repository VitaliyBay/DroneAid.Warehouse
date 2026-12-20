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

    public Guid? UserId { get; init; }
}
