using System.Security.Claims;
using System.Text.Encodings.Web;
using DroneAid.Barcelona.Api.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace DroneAid.Barcelona.Api.Security;

public static class SessionAuthentication
{
    public const string Scheme = "Session";
}

/// <summary>Signs a request in from the session cookie, and answers 401/403 with the API's error shape.</summary>
public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    SessionService sessions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(SessionService.CookieName, out var token) || string.IsNullOrEmpty(token))
        {
            return AuthenticateResult.NoResult();
        }

        var user = await sessions.ValidateAsync(token, Context.RequestAborted);
        if (user is null)
        {
            return AuthenticateResult.NoResult(); // a stale cookie is the same as none
        }

        // Read from the database on every request, so a change of role or permissions takes effect at once.
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.Role, user.Role)
        };
        claims.AddRange(Roles.Effective(user.Role, user.ExtraPermissions, user.RemovedPermissions)
            .Select(permission => new Claim(PermissionClaim.Type, permission)));
        if (user.MustChangePassword)
        {
            claims.Add(new Claim(PermissionClaim.PasswordChangePending, "true"));
        }

        var identity = new ClaimsIdentity(claims, SessionAuthentication.Scheme);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SessionAuthentication.Scheme));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        await Response.WriteAsJsonAsync(new ApiError("auth.required", "Sign in to continue.").ToBody());
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        var mustChange = Context.User.HasClaim(claim => claim.Type == PermissionClaim.PasswordChangePending);
        var error = mustChange
            ? new ApiError("auth.passwordChangeRequired", "Change your temporary password to continue.")
            : new ApiError("auth.forbidden", "You do not have access to this.");
        await Response.WriteAsJsonAsync(error.ToBody());
    }
}
