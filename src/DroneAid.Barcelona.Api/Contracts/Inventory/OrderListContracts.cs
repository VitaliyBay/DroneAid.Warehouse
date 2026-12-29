using DroneAid.Barcelona.Api.Inventory;
using DroneAid.Barcelona.Api.Models;

namespace DroneAid.Barcelona.Api.Contracts.Inventory;

/// <summary>A drone in To order. <c>Included</c> says whether its components are counted in the list.</summary>
public sealed record OrderListDroneResponse(
    Guid Id,
    string Code,
    string? Nickname,
    DroneType Type,
    DateTimeOffset CreatedAtUtc,
    bool Included,
    bool HasComponents);

/// <summary>The parts to buy for the included drones, as they were at <c>GeneratedAtUtc</c>.</summary>
public sealed record OrderListResponse(
    DateTimeOffset GeneratedAtUtc,
    int AnalogCount,
    int DigitalCount,
    IReadOnlyList<OrderListDroneResponse> Drones,
    IReadOnlyList<OrderListItem> Items);
