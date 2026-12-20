using System.ComponentModel.DataAnnotations;

namespace DroneAid.Barcelona.Api.Contracts.Users;

public sealed class CreateUserRequest
{
    [Required]
    [StringLength(100, MinimumLength = 3)]
    public string UserName { get; init; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string Role { get; init; } = string.Empty;
}

public sealed class UpdateUserRequest
{
    [Required]
    [StringLength(50)]
    public string Role { get; init; } = string.Empty;

    public bool IsActive { get; init; }

    [MaxLength(20)]
    public List<string> ExtraPermissions { get; init; } = [];

    [MaxLength(20)]
    public List<string> RemovedPermissions { get; init; } = [];
}

public sealed record UserResponse(
    Guid Id,
    string UserName,
    string Role,
    bool IsActive,
    bool MustChangePassword,
    DateTimeOffset? LockedUntilUtc,
    IReadOnlyList<string> ExtraPermissions,
    IReadOnlyList<string> RemovedPermissions,
    IReadOnlyList<string> Permissions,
    DateTimeOffset CreatedAtUtc);

public sealed record RoleResponse(string Role, IReadOnlyList<string> Permissions);

/// <summary>Returned once, when an account is created or its password reset: the temporary password is not stored anywhere readable.</summary>
public sealed record UserWithTemporaryPasswordResponse(UserResponse User, string TemporaryPassword);
