using System.Security.Claims;
using DroneAid.Barcelona.Api.Contracts.Users;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DroneAid.Barcelona.Api.Controllers;

/// <summary>Accounts, roles and permissions. Only people with <c>users.manage</c> (the super administrator).</summary>
[ApiController]
[Route("api/users")]
[Authorize(Policy = Permissions.UsersManage)]
public sealed class UsersController(AccountService accounts) : ControllerBase
{
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> List(CancellationToken cancellationToken) =>
        Ok(await accounts.ListAsync(cancellationToken));

    [HttpGet("roles")]
    public ActionResult<IReadOnlyList<RoleResponse>> RolesAndPermissions() =>
        Ok(Roles.All.Select(role => new RoleResponse(role, Roles.PermissionsOf(role))).ToList());

    /// <summary>Creates an account with a temporary password that is shown once, in this answer only.</summary>
    [HttpPost]
    public async Task<ActionResult<UserWithTemporaryPasswordResponse>> Create(
        [FromBody] CreateUserRequest request, CancellationToken cancellationToken) =>
        ToResult(await accounts.CreateAsync(ActorId, request.UserName, request.Role, cancellationToken), created: true);

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UserResponse>> Update(
        Guid id, [FromBody] UpdateUserRequest request, CancellationToken cancellationToken) =>
        ToResult(await accounts.UpdateAsync(ActorId, id, request, cancellationToken));

    [HttpPost("{id:guid}/reset-password")]
    public async Task<ActionResult<UserWithTemporaryPasswordResponse>> ResetPassword(Guid id, CancellationToken cancellationToken) =>
        ToResult(await accounts.ResetPasswordAsync(ActorId, id, cancellationToken));

    private ActionResult<T> ToResult<T>(AccountResult<T> result, bool created = false) =>
        result.Succeeded
            ? created ? StatusCode(StatusCodes.Status201Created, result.Value) : Ok(result.Value)
            : StatusCode(result.Status, result.Error!.ToBody());
}
