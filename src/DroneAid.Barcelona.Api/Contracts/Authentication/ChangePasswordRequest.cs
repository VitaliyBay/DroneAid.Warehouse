using System.ComponentModel.DataAnnotations;

namespace DroneAid.Barcelona.Api.Contracts.Authentication;

public sealed class ChangePasswordRequest
{
    [Required]
    [StringLength(256, MinimumLength = 1)]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required]
    [StringLength(256, MinimumLength = 1)]
    public string NewPassword { get; init; } = string.Empty;
}
