using System.Security.Claims;
using DroneAid.Barcelona.Api.Contracts;
using DroneAid.Barcelona.Api.Contracts.Authentication;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace DroneAid.Barcelona.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthenticationController(SignInService signIn, SessionService sessions, AccountService accounts) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationConfiguration.LoginRateLimit)]
    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        // A browser that signs in again does not keep its old session behind.
        if (Request.Cookies.TryGetValue(SessionService.CookieName, out var oldToken) && !string.IsNullOrEmpty(oldToken))
        {
            await sessions.RevokeAsync(oldToken, cancellationToken);
        }

        // Neither the typed user name nor the password is logged: people mistype one into the other.
        var result = await signIn.SignInAsync(request.UserName, request.Password, cancellationToken);
        if (!result.Succeeded)
        {
            return Unauthorized(new ApiError("auth.invalid", "The username or password is incorrect.").ToBody());
        }

        sessions.WriteCookie(Response, result.Token!);
        return Ok(ToResponse(result.User!));
    }

    /// <summary>Who is signed in (the web app asks this when it starts, since it cannot read the cookie).</summary>
    [AllowPasswordChangePending]
    [HttpGet("me")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<LoginResponse> Me() =>
        Ok(new LoginResponse(
            User.Identity!.Name!,
            User.FindFirstValue(ClaimTypes.Role)!,
            User.FindAll(PermissionClaim.Type).Select(claim => claim.Value).Order(StringComparer.Ordinal).ToList(),
            User.HasClaim(claim => claim.Type == PermissionClaim.PasswordChangePending)));

    /// <summary>
    /// Changes the signed-in person's own password (the way out of a temporary one). Other sessions of the account end.
    /// </summary>
    [AllowPasswordChangePending]
    [EnableRateLimiting(AuthenticationConfiguration.LoginRateLimit)]
    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var tokenHash = Request.Cookies.TryGetValue(SessionService.CookieName, out var token) && !string.IsNullOrEmpty(token)
            ? SessionService.Hash(token)
            : null;
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await accounts.ChangePasswordAsync(userId, tokenHash, request.CurrentPassword, request.NewPassword, cancellationToken);
        return result.Succeeded ? NoContent() : StatusCode(result.Status, result.Error!.ToBody());
    }

    /// <summary>Ends the session on the server, so the cookie is useless even if someone kept a copy.</summary>
    [AllowAnonymous]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (Request.Cookies.TryGetValue(SessionService.CookieName, out var token) && !string.IsNullOrEmpty(token)
            && await sessions.RevokeAsync(token, cancellationToken) is { } userId)
        {
            await signIn.RecordLogoutAsync(userId, cancellationToken);
        }

        sessions.ClearCookie(Response);
        return NoContent();
    }

    private static LoginResponse ToResponse(Models.AppUser user) => new(
        user.UserName,
        user.Role,
        Roles.Effective(user.Role, user.ExtraPermissions, user.RemovedPermissions),
        user.MustChangePassword);
}
