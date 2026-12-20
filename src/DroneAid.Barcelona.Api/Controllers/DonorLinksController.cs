using System.Security.Claims;
using DroneAid.Barcelona.Api.Contracts.DonorLinks;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DroneAid.Barcelona.Api.Controllers;

/// <summary>How mentors manage the links donors use to see one drone (permission <c>donor-links.manage</c>).</summary>
[ApiController]
[Authorize(Policy = Permissions.DonorLinksManage)]
[ResponseCache(NoStore = true)] // the answer to a create carries the secret path and passcode
public sealed class DonorLinksController(DonorLinkService links) : ControllerBase
{
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("api/drones/{droneId:guid}/donor-links")]
    public async Task<ActionResult<IReadOnlyList<DonorLinkResponse>>> List(Guid droneId, CancellationToken cancellationToken) =>
        ToResult(await links.ListAsync(droneId, cancellationToken));

    /// <summary>Creates a link. The answer holds its secret path and the passcode once; neither can be looked up later.</summary>
    [HttpPost("api/drones/{droneId:guid}/donor-links")]
    public async Task<ActionResult<CreatedDonorLinkResponse>> Create(
        Guid droneId, [FromBody] CreateDonorLinkRequest request, CancellationToken cancellationToken) =>
        ToResult(await links.CreateAsync(ActorId, droneId, request.Passcode, request.ValidDays, cancellationToken), created: true);

    [HttpPost("api/donor-links/{id:guid}/renew")]
    public async Task<ActionResult<DonorLinkResponse>> Renew(
        Guid id, [FromBody] RenewDonorLinkRequest request, CancellationToken cancellationToken) =>
        ToResult(await links.RenewAsync(ActorId, id, request.ValidDays, cancellationToken));

    [HttpPost("api/donor-links/{id:guid}/revoke")]
    public async Task<ActionResult<DonorLinkResponse>> Revoke(Guid id, CancellationToken cancellationToken) =>
        ToResult(await links.RevokeAsync(ActorId, id, cancellationToken));

    [HttpPut("api/donor-links/{id:guid}/passcode")]
    public async Task<ActionResult<DonorLinkResponse>> ChangePasscode(
        Guid id, [FromBody] ChangePasscodeRequest request, CancellationToken cancellationToken) =>
        ToResult(await links.ChangePasscodeAsync(ActorId, id, request.Passcode, cancellationToken));

    private ActionResult<T> ToResult<T>(AccountResult<T> result, bool created = false) =>
        result.Succeeded
            ? created ? StatusCode(StatusCodes.Status201Created, result.Value) : Ok(result.Value)
            : StatusCode(result.Status, result.Error!.ToBody());
}
