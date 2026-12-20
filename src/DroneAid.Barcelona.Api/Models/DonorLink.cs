namespace DroneAid.Barcelona.Api.Models;

/// <summary>
/// A link that lets a donor see one drone: a long random token in the address plus a passcode the mentor tells the
/// donor. Only hashes are stored (the token's SHA-256 and the passcode's PBKDF2), so a copy of the database opens nothing.
/// </summary>
public sealed class DonorLink
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid DroneId { get; init; }

    public Drone Drone { get; init; } = null!;

    public string TokenHash { get; init; } = string.Empty;

    public string PasscodeHash { get; set; } = string.Empty;

    public string PasscodeSalt { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; init; }

    public Guid CreatedByUserId { get; init; }

    public DateTimeOffset ExpiresAtUtc { get; set; }

    public DateTimeOffset? RevokedAtUtc { get; set; }

    public int FailedPasscodeCount { get; set; }

    /// <summary>After too many wrong passcodes the link refuses everybody until this time.</summary>
    public DateTimeOffset? BlockedUntilUtc { get; set; }

    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}

/// <summary>A donor's short session on one link. Like staff sessions only the token's hash is stored.</summary>
public sealed class DonorSession
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string TokenHash { get; init; } = string.Empty;

    public Guid DonorLinkId { get; init; }

    public DonorLink DonorLink { get; init; } = null!;

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset ExpiresAtUtc { get; init; }
}
