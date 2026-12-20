namespace DroneAid.Barcelona.Api.Models;

public sealed class AppUser
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string UserName { get; init; } = string.Empty;

    public string NormalizedUserName { get; init; } = string.Empty;

    public string PasswordHash { get; init; } = string.Empty;

    public string PasswordSalt { get; init; } = string.Empty;

    public string Role { get; init; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>A deactivated account cannot sign in and its sessions stop working at once; the record stays for the audit trail.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Wrong passwords since the last successful sign-in (reset to 0 when the account is locked out or signs in).</summary>
    public int FailedLoginCount { get; set; }

    /// <summary>
    /// Changes whenever the failed-attempt counter does. Two sign-in attempts that run at the same time cannot both
    /// write the same count (the second save fails and retries), so parallel guesses cannot dodge the lockout.
    /// </summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    /// <summary>While this is in the future the account refuses every sign-in, whatever the password.</summary>
    public DateTimeOffset? LockoutEndUtc { get; set; }
}
