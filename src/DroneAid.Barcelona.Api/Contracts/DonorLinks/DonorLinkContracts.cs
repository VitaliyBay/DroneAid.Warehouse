using System.ComponentModel.DataAnnotations;
using DroneAid.Barcelona.Api.Models;

namespace DroneAid.Barcelona.Api.Contracts.DonorLinks;

public sealed class CreateDonorLinkRequest
{
    /// <summary>The passcode the mentor chose (6 to 100 characters). Empty: the API makes one and returns it once.</summary>
    [StringLength(100)]
    public string? Passcode { get; init; }

    /// <summary>How many days the link works (default 30).</summary>
    [Range(1, 365)]
    public int? ValidDays { get; init; }
}

public sealed class RenewDonorLinkRequest
{
    [Range(1, 365)]
    public int? ValidDays { get; init; }
}

public sealed class ChangePasscodeRequest
{
    [Required]
    [StringLength(100)]
    public string Passcode { get; init; } = string.Empty;
}

public sealed record DonorLinkResponse(
    Guid Id,
    Guid DroneId,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? RevokedAtUtc);

/// <summary>Returned once, when a link is created: the token and the passcode cannot be looked up later.</summary>
public sealed record CreatedDonorLinkResponse(DonorLinkResponse Link, string Path, string Passcode);

public sealed class DonorAccessRequest
{
    [Required]
    [StringLength(200)]
    public string Token { get; init; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string Passcode { get; init; } = string.Empty;
}

public sealed record DonorComponentResponse(string Name, string? Detail, int Quantity);

public sealed record DonorVideoResponse(string Url, string? Label, DateOnly? TestedOn);

/// <summary>What a donor sees of one drone. Internal issues, notes and ids of other records are never part of it.</summary>
public sealed record DonorDroneResponse(
    string Code,
    string? Nickname,
    DroneType Type,
    DroneStatus Status,
    DateTimeOffset StatusChangedAtUtc,
    DateTimeOffset LinkExpiresAtUtc,
    IReadOnlyList<DonorComponentResponse> Components,
    IReadOnlyList<DonorVideoResponse> Videos);
