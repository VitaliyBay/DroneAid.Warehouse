using DroneAid.Barcelona.Api.Contracts;
using DroneAid.Barcelona.Api.Contracts.DonorLinks;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DroneAid.Barcelona.Api.Controllers;

/// <summary>
/// What a donor can do: open a link with its passcode and look at one drone. Separate from the staff API: it has its own
/// cookie (<c>da_donor</c>, only sent to <c>/api/donor</c>) and returns a narrower view. Nothing here accepts a staff session.
/// </summary>
[ApiController]
[Route("api/donor")]
[AllowAnonymous]
[ResponseCache(NoStore = true)]
public sealed class DonorController(DonorLinkService links, DonorSessionCookie cookie) : ControllerBase
{
    private static readonly ApiError Invalid = new("donor.invalid", "The link or the passcode is not valid.");

    [HttpPost("access")]
    [EnableRateLimiting(AuthenticationConfiguration.DonorRateLimit)]
    public async Task<IActionResult> Access([FromBody] DonorAccessRequest request, CancellationToken cancellationToken)
    {
        var sessionToken = await links.AccessAsync(request.Token.Trim(), request.Passcode.Trim(), cancellationToken);
        if (sessionToken is null)
        {
            return Unauthorized(Invalid.ToBody());
        }

        cookie.Write(Response, sessionToken);
        return NoContent();
    }

    [HttpGet("drone")]
    public async Task<ActionResult<DonorDroneResponse>> Drone(CancellationToken cancellationToken)
    {
        if (!Request.Cookies.TryGetValue(DonorSessionCookie.Name, out var token) || string.IsNullOrEmpty(token))
        {
            return Unauthorized(Invalid.ToBody());
        }

        var linkToken = Request.Headers["X-Donor-Link"].ToString();
        var drone = string.IsNullOrEmpty(linkToken) ? null : await links.GetDroneAsync(token, linkToken, cancellationToken);
        return drone is null ? Unauthorized(Invalid.ToBody()) : Ok(drone);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (Request.Cookies.TryGetValue(DonorSessionCookie.Name, out var token) && !string.IsNullOrEmpty(token))
        {
            await links.EndSessionAsync(token, cancellationToken);
        }

        cookie.Clear(Response);
        return NoContent();
    }
}
