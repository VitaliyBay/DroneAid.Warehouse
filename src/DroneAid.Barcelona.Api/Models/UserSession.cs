namespace DroneAid.Barcelona.Api.Models;

/// <summary>
/// A signed-in browser. The cookie holds a random token; only its SHA-256 hash is stored, so a copy of the
/// database cannot be used to sign in. Deleting the row signs the browser out at once.
/// </summary>
public sealed class UserSession
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string TokenHash { get; init; } = string.Empty;

    public Guid UserId { get; init; }

    public AppUser User { get; init; } = null!;

    public DateTimeOffset CreatedAtUtc { get; init; }

    /// <summary>The session ends here even if it is used all the time.</summary>
    public DateTimeOffset ExpiresAtUtc { get; init; }

    /// <summary>The session also ends when it is not used for the idle timeout.</summary>
    public DateTimeOffset LastSeenUtc { get; set; }
}
