using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Authorization;

namespace DroneAid.Barcelona.Api.Security;

public static class PermissionClaim
{
    public const string Type = "da:permission";
    public const string PasswordChangePending = "da:password-change-pending";
}

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.HasClaim(PermissionClaim.Type, requirement.Permission))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

/// <summary>Marks the few endpoints a person who must still change a temporary password may call.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AllowPasswordChangePendingAttribute : Attribute;

/// <summary>Until the temporary password is replaced, nothing but changing it (and signing out) works.</summary>
public sealed class PasswordChangeRequirement : IAuthorizationRequirement;

public sealed class PasswordChangeHandler : AuthorizationHandler<PasswordChangeRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PasswordChangeRequirement requirement)
    {
        var endpoint = (context.Resource as HttpContext)?.GetEndpoint();
        if (!context.User.HasClaim(c => c.Type == PermissionClaim.PasswordChangePending)
            || endpoint?.Metadata.GetMetadata<AllowPasswordChangePendingAttribute>() is not null)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
