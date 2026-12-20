namespace DroneAid.Barcelona.Api.Security;

/// <summary>Sign-in and session settings (configuration section <c>Authentication</c>).</summary>
public sealed class AuthOptions
{
    public const string Section = "Authentication";

    /// <summary>A session that is not used for this long ends.</summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromHours(8);

    /// <summary>A session ends after this long even if it is used all the time.</summary>
    public TimeSpan AbsoluteLifetime { get; set; } = TimeSpan.FromDays(7);

    /// <summary>Wrong passwords in a row that lock the account.</summary>
    public int MaxFailedAttempts { get; set; } = 5;

    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Sign-in requests the API accepts per minute in total (each one costs a password hash, so a flood would
    /// otherwise use all the CPU). Behind the web proxy every visitor shares one address, so this is not per person.
    /// </summary>
    public int LoginRequestsPerMinute { get; set; } = 30;

    /// <summary>A donor's session on a link (it is short on purpose: a donor only looks).</summary>
    public TimeSpan DonorSessionLifetime { get; set; } = TimeSpan.FromHours(2);

    /// <summary>How long a new donor link works when the mentor does not say.</summary>
    public int DonorLinkDefaultDays { get; set; } = 30;

    /// <summary>Donor passcode checks per minute in total (each costs a password hash).</summary>
    public int DonorRequestsPerMinute { get; set; } = 30;

    /// <summary>
    /// Whether the session cookie is sent only over HTTPS. Unset means: yes everywhere except the Development
    /// environment (local Docker runs on plain http://localhost).
    /// </summary>
    public bool? SecureCookie { get; set; }
}
