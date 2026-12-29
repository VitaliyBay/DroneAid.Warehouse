using DroneAid.Barcelona.Api.Contracts.Inventory;
using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Inventory;
using DroneAid.Barcelona.Api.Models;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DroneAid.Barcelona.Api.Controllers;

/// <summary>What to buy for the drones in To order. It shows drones, so it needs both permissions. Read-only.</summary>
[ApiController]
[Route("api/order-list")]
[Authorize(Policy = Permissions.DronesView)]
[Authorize(Policy = Permissions.OrderListView)]
public sealed class OrderListController(DroneAidDbContext database, TimeProvider clock) : ControllerBase
{
    /// <summary>Every drone in To order counts, except the <paramref name="excluded"/> ones (already ordered).</summary>
    [HttpGet]
    public async Task<ActionResult<OrderListResponse>> Get([FromQuery] Guid[] excluded, CancellationToken cancellationToken)
    {
        var drones = await database.Drones.AsNoTracking()
            .Include(drone => drone.Components)
            .Where(drone => drone.Status == DroneStatus.ToOrder)
            .OrderBy(drone => drone.NormalizedCode)
            .ToListAsync(cancellationToken);
        var included = drones.Where(drone => !excluded.Contains(drone.Id)).ToList();
        var items = OrderListCalculator.Calculate(included
            .SelectMany(drone => drone.Components.OrderBy(component => component.SortOrder))
            .Select(component => new OrderListPart(component.Name, component.Detail, component.Quantity)));

        return Ok(new OrderListResponse(
            clock.GetUtcNow(),
            included.Count(drone => drone.Type == DroneType.Analog),
            included.Count(drone => drone.Type == DroneType.Digital),
            drones.Select(drone => new OrderListDroneResponse(
                drone.Id,
                drone.Code,
                drone.Nickname,
                drone.Type,
                drone.CreatedAtUtc,
                included.Contains(drone),
                drone.Components.Count > 0)).ToList(),
            items));
    }
}
