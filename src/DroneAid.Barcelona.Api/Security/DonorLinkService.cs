using System.Security.Cryptography;
using DroneAid.Barcelona.Api.Contracts;
using DroneAid.Barcelona.Api.Contracts.DonorLinks;
using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Models;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DroneAid.Barcelona.Api.Security;

public static class DonorLinkStatus
{
    public const string Active = "Active";
    public const string Expired = "Expired";
    public const string Revoked = "Revoked";
    public const string Blocked = "Blocked";
}

/// <summary>
/// Donor links: how mentors create, renew, revoke and re-passcode them, and how a donor trades a token and a passcode
/// for a short session on one drone. Every refusal on the donor side is the same <c>donor.invalid</c>, so a visitor
/// cannot tell a wrong passcode from an expired, revoked, blocked or unknown link.
/// </summary>
public sealed class DonorLinkService(DroneAidDbContext database, IOptions<AuthOptions> options, TimeProvider clock)
{
    // A retry repeats the (expensive) passcode hash, so only a few are allowed.
    private const int MaxAttempts = 3;

    // A real PBKDF2 hash to compare against when there is no usable link, so refusals take as long as real checks.
    private static readonly PasswordHash Decoy = PasswordHasher.CreateHash("decoy-passcode");

    public static string Hash(string token) => SessionService.Hash(token);

    private static string Status(DonorLink link, DateTimeOffset now) =>
        link.RevokedAtUtc is not null ? DonorLinkStatus.Revoked
        : link.ExpiresAtUtc <= now ? DonorLinkStatus.Expired
        : link.BlockedUntilUtc > now ? DonorLinkStatus.Blocked
        : DonorLinkStatus.Active;

    private DonorLinkResponse ToResponse(DonorLink link) => new(
        link.Id, link.DroneId, Status(link, clock.GetUtcNow()), link.CreatedAtUtc, link.ExpiresAtUtc, link.RevokedAtUtc);

    private void Audit(string type, Guid? actorId, Guid linkId, string? extra = null) =>
        database.AuthAuditEvents.Add(new AuthAuditEvent
        {
            AtUtc = clock.GetUtcNow(),
            Type = type,
            ActorUserId = actorId,
            Detail = extra is null ? $"link {linkId}" : $"link {linkId}; {extra}"
        });

    private static AccountResult<T> Fail<T>(int status, string code, string message) => AccountResult.Fail<T>(status, code, message);

    // ----- Mentors -----

    public async Task<AccountResult<IReadOnlyList<DonorLinkResponse>>> ListAsync(Guid droneId, CancellationToken cancellationToken)
    {
        if (!await database.Drones.AnyAsync(drone => drone.Id == droneId, cancellationToken))
        {
            return Fail<IReadOnlyList<DonorLinkResponse>>(StatusCodes.Status404NotFound, "drone.notFound", "The drone could not be found.");
        }

        var links = await database.DonorLinks.AsNoTracking().Where(link => link.DroneId == droneId).ToListAsync(cancellationToken);
        return AccountResult.Ok<IReadOnlyList<DonorLinkResponse>>(
            links.OrderByDescending(link => link.CreatedAtUtc).Select(ToResponse).ToList());
    }

    public async Task<AccountResult<CreatedDonorLinkResponse>> CreateAsync(
        Guid actorId, Guid droneId, string? passcode, int? validDays, CancellationToken cancellationToken)
    {
        if (!await database.Drones.AnyAsync(drone => drone.Id == droneId, cancellationToken))
        {
            return Fail<CreatedDonorLinkResponse>(StatusCodes.Status404NotFound, "drone.notFound", "The drone could not be found.");
        }

        passcode = string.IsNullOrWhiteSpace(passcode) ? PasswordPolicy.GeneratePasscode() : passcode.Trim();
        if (passcode.Length < PasswordPolicy.MinimumPasscodeLength)
        {
            return AccountResult.Fail<CreatedDonorLinkResponse>(
                StatusCodes.Status400BadRequest, "donor.passcodeTooShort", "The passcode is too short.",
                new { minimum = PasswordPolicy.MinimumPasscodeLength });
        }

        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var hash = PasswordHasher.CreateHash(passcode);
        var now = clock.GetUtcNow();
        var link = new DonorLink
        {
            DroneId = droneId,
            TokenHash = Hash(token),
            PasscodeHash = hash.Hash,
            PasscodeSalt = hash.Salt,
            CreatedAtUtc = now,
            CreatedByUserId = actorId,
            ExpiresAtUtc = now.AddDays(validDays ?? options.Value.DonorLinkDefaultDays)
        };
        database.DonorLinks.Add(link);
        Audit(AuthAuditEventTypes.DonorLinkCreated, actorId, link.Id);
        await database.SaveChangesAsync(cancellationToken);
        return AccountResult.Ok(new CreatedDonorLinkResponse(ToResponse(link), $"/donor/{token}", passcode));
    }

    private async Task<DonorLink?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await database.DonorLinks.SingleOrDefaultAsync(link => link.Id == id, cancellationToken);

    private static AccountResult<DonorLinkResponse> NotFound() =>
        Fail<DonorLinkResponse>(StatusCodes.Status404NotFound, "donor.linkNotFound", "The link could not be found.");

    /// <summary>Starts a new validity period from now (also for an expired link). A revoked link stays revoked.</summary>
    public async Task<AccountResult<DonorLinkResponse>> RenewAsync(Guid actorId, Guid id, int? validDays, CancellationToken cancellationToken)
    {
        var link = await FindAsync(id, cancellationToken);
        if (link is null)
        {
            return NotFound();
        }

        if (link.RevokedAtUtc is not null)
        {
            return Fail<DonorLinkResponse>(StatusCodes.Status409Conflict, "donor.linkRevoked", "A revoked link cannot be renewed. Create a new one.");
        }

        link.ExpiresAtUtc = clock.GetUtcNow().AddDays(validDays ?? options.Value.DonorLinkDefaultDays);
        link.ConcurrencyStamp = Guid.NewGuid();
        Audit(AuthAuditEventTypes.DonorLinkRenewed, actorId, link.Id);
        return await SaveAsync(link, cancellationToken);
    }

    public async Task<AccountResult<DonorLinkResponse>> RevokeAsync(Guid actorId, Guid id, CancellationToken cancellationToken)
    {
        var link = await FindAsync(id, cancellationToken);
        if (link is null)
        {
            return NotFound();
        }

        if (link.RevokedAtUtc is null)
        {
            link.RevokedAtUtc = clock.GetUtcNow();
            link.ConcurrencyStamp = Guid.NewGuid();
            database.DonorSessions.RemoveRange(await database.DonorSessions.Where(item => item.DonorLinkId == id).ToListAsync(cancellationToken));
            Audit(AuthAuditEventTypes.DonorLinkRevoked, actorId, link.Id);
        }

        return await SaveAsync(link, cancellationToken);
    }

    /// <summary>A new passcode: the donor's open sessions end and a block after wrong tries is lifted.</summary>
    public async Task<AccountResult<DonorLinkResponse>> ChangePasscodeAsync(
        Guid actorId, Guid id, string passcode, CancellationToken cancellationToken)
    {
        var link = await FindAsync(id, cancellationToken);
        if (link is null)
        {
            return NotFound();
        }

        passcode = passcode.Trim();
        if (passcode.Length < PasswordPolicy.MinimumPasscodeLength)
        {
            return AccountResult.Fail<DonorLinkResponse>(
                StatusCodes.Status400BadRequest, "donor.passcodeTooShort", "The passcode is too short.",
                new { minimum = PasswordPolicy.MinimumPasscodeLength });
        }

        var hash = PasswordHasher.CreateHash(passcode);
        link.PasscodeHash = hash.Hash;
        link.PasscodeSalt = hash.Salt;
        link.FailedPasscodeCount = 0;
        link.BlockedUntilUtc = null;
        link.ConcurrencyStamp = Guid.NewGuid();
        database.DonorSessions.RemoveRange(await database.DonorSessions.Where(item => item.DonorLinkId == id).ToListAsync(cancellationToken));
        Audit(AuthAuditEventTypes.DonorPasscodeChanged, actorId, link.Id);
        return await SaveAsync(link, cancellationToken);
    }

    private async Task<AccountResult<DonorLinkResponse>> SaveAsync(DonorLink link, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Fail<DonorLinkResponse>(StatusCodes.Status409Conflict, "donor.conflict", "The link was changed at the same time. Reload and try again.");
        }

        return AccountResult.Ok(ToResponse(link));
    }

    // ----- Donors -----

    /// <summary>Checks the token and passcode. Returns the secret session token, or null (always the same refusal).</summary>
    public async Task<string?> AccessAsync(string token, string passcode, CancellationToken cancellationToken)
    {
        var tokenHash = Hash(token);
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var link = await database.DonorLinks.SingleOrDefaultAsync(item => item.TokenHash == tokenHash, cancellationToken);
            var now = clock.GetUtcNow();
            if (link is null || link.RevokedAtUtc is not null || link.ExpiresAtUtc <= now || link.BlockedUntilUtc > now)
            {
                PasswordHasher.Verify(passcode, Decoy.Hash, Decoy.Salt);
                return null;
            }

            if (PasswordHasher.Verify(passcode, link.PasscodeHash, link.PasscodeSalt))
            {
                var sessionToken = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
                database.DonorSessions.Add(new DonorSession
                {
                    TokenHash = Hash(sessionToken),
                    DonorLinkId = link.Id,
                    CreatedAtUtc = now,
                    ExpiresAtUtc = now + options.Value.DonorSessionLifetime
                });
                link.FailedPasscodeCount = 0;
                link.ConcurrencyStamp = Guid.NewGuid();
                Audit(AuthAuditEventTypes.DonorAccess, null, link.Id);
                try
                {
                    await database.SaveChangesAsync(cancellationToken);
                    return sessionToken;
                }
                catch (DbUpdateConcurrencyException)
                {
                    await ResetTrackingAsync();
                    continue;
                }
            }

            link.FailedPasscodeCount++;
            link.ConcurrencyStamp = Guid.NewGuid();
            if (link.FailedPasscodeCount >= options.Value.MaxFailedAttempts)
            {
                link.BlockedUntilUtc = now + options.Value.LockoutDuration;
                link.FailedPasscodeCount = 0;
                Audit(AuthAuditEventTypes.DonorLinkBlocked, null, link.Id);
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
                return null;
            }
            catch (DbUpdateConcurrencyException)
            {
                await ResetTrackingAsync();
            }
        }

        return null;
    }

    private Task ResetTrackingAsync()
    {
        database.ChangeTracker.Clear(); // reread the link: a parallel wrong passcode changed its counter
        return Task.CompletedTask;
    }

    /// <summary>The drone view for a donor session token, or null when the session or the link is no longer valid.</summary>
    public async Task<DonorDroneResponse?> GetDroneAsync(string sessionToken, string linkToken, CancellationToken cancellationToken)
    {
        var hash = Hash(sessionToken);
        var session = await database.DonorSessions.AsNoTracking()
            .Include(item => item.DonorLink).ThenInclude(link => link.Drone).ThenInclude(drone => drone.Components)
            .Include(item => item.DonorLink).ThenInclude(link => link.Drone).ThenInclude(drone => drone.Videos)
            .AsSplitQuery()
            .SingleOrDefaultAsync(item => item.TokenHash == hash, cancellationToken);
        var now = clock.GetUtcNow();
        if (session is null || session.ExpiresAtUtc <= now)
        {
            return null;
        }

        var link = session.DonorLink;
        // The page shows the link in its address: a session that belongs to another link must not answer for it.
        if (link.TokenHash != Hash(linkToken))
        {
            return null;
        }

        if (link.RevokedAtUtc is not null || link.ExpiresAtUtc <= now)
        {
            return null;
        }

        var drone = link.Drone;
        return new DonorDroneResponse(
            drone.Code,
            drone.Nickname,
            drone.Type,
            drone.Status,
            drone.StatusChangedAtUtc,
            link.ExpiresAtUtc,
            drone.Components.OrderBy(item => item.SortOrder).Select(item => new DonorComponentResponse(item.Name, item.Detail, item.Quantity)).ToList(),
            drone.Videos.OrderByDescending(item => item.TestedOn ?? DateOnly.MinValue).ThenByDescending(item => item.AddedAtUtc)
                .Select(item => new DonorVideoResponse(item.Url, item.Label, item.TestedOn)).ToList());
    }

    public async Task EndSessionAsync(string sessionToken, CancellationToken cancellationToken)
    {
        var hash = Hash(sessionToken);
        var session = await database.DonorSessions.SingleOrDefaultAsync(item => item.TokenHash == hash, cancellationToken);
        if (session is not null)
        {
            database.DonorSessions.Remove(session);
            await database.SaveChangesAsync(cancellationToken);
        }
    }
}
