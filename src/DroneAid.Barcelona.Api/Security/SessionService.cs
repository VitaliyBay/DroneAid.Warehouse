using System.Security.Cryptography;
using System.Text;
using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Models;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DroneAid.Barcelona.Api.Security;

/// <summary>Creates, validates and ends the server-side sessions behind the session cookie.</summary>
public sealed class SessionService(
    DroneAidDbContext database,
    IOptions<AuthOptions> options,
    TimeProvider clock,
    IHostEnvironment environment)
{
    public const string CookieName = "da_session";

    private static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(1);

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>Starts a session and returns the secret token for the cookie (it is not stored anywhere else).</summary>
    public async Task<string> CreateAsync(AppUser user, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        database.UserSessions.Add(new UserSession
        {
            TokenHash = Hash(token),
            UserId = user.Id,
            CreatedAtUtc = now,
            ExpiresAtUtc = now + options.Value.AbsoluteLifetime,
            LastSeenUtc = now
        });
        await database.SaveChangesAsync(cancellationToken);
        return token;
    }

    /// <summary>The account behind a token, or null when the session is unknown, expired, idle too long or its account is deactivated.</summary>
    public async Task<AppUser?> ValidateAsync(string token, CancellationToken cancellationToken)
    {
        var hash = Hash(token);
        var session = await database.UserSessions
            .Include(item => item.User)
            .SingleOrDefaultAsync(item => item.TokenHash == hash, cancellationToken);
        if (session is null)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        if (session.ExpiresAtUtc <= now || session.LastSeenUtc + options.Value.IdleTimeout <= now)
        {
            database.UserSessions.Remove(session);
            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // A parallel request with the same expired token already removed it.
            }

            return null;
        }

        if (!session.User.IsActive)
        {
            return null;
        }

        if (now - session.LastSeenUtc >= TouchInterval)
        {
            session.LastSeenUtc = now; // sliding idle timeout, written at most once a minute
            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return null; // the session was ended (sign-out) while this request was running
            }
        }

        return session.User;
    }

    /// <summary>Ends the session of a token. Returns the account it belonged to, or null when it was unknown.</summary>
    public async Task<Guid?> RevokeAsync(string token, CancellationToken cancellationToken)
    {
        var hash = Hash(token);
        var session = await database.UserSessions
            .SingleOrDefaultAsync(item => item.TokenHash == hash, cancellationToken);
        if (session is null)
        {
            return null;
        }

        database.UserSessions.Remove(session);
        await database.SaveChangesAsync(cancellationToken);
        return session.UserId;
    }

    public void WriteCookie(HttpResponse response, string token) =>
        response.Cookies.Append(CookieName, token, CookieOptions());

    public void ClearCookie(HttpResponse response) =>
        response.Cookies.Delete(CookieName, CookieOptions());

    private CookieOptions CookieOptions() => new()
    {
        HttpOnly = true, // JavaScript cannot read it, so a script injected into a page cannot steal it
        SameSite = SameSiteMode.Strict, // never sent with a request started from another site
        Secure = options.Value.SecureCookie ?? !environment.IsDevelopment(),
        Path = "/",
        IsEssential = true
        // No expiry: a browser session cookie. The server enforces the idle and absolute limits.
    };
}
