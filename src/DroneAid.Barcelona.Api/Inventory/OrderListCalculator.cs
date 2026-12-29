namespace DroneAid.Barcelona.Api.Inventory;

/// <summary>How an item is bought: single pieces, packs of one part, or kits of several parts.</summary>
public enum OrderUnit
{
    Piece,
    Pack,
    Kit
}

/// <summary>A number of pieces of one component, as recorded on the drones.</summary>
public sealed record OrderListPart(string Name, string? Model, long Quantity);

/// <summary>One line to buy. For a pack or a kit, <c>Parts</c> are the pieces the drones need from it.</summary>
public sealed record OrderListItem(string Name, string? Model, OrderUnit Unit, long Quantity, IReadOnlyList<OrderListPart> Parts);

/// <summary>Adds up the components of several drones into what has to be bought (docs/features/order-list.md).</summary>
public static class OrderListCalculator
{
    private sealed record SupplierPack(string Name, string? Model, OrderUnit Unit, IReadOnlyList<OrderListPart> Contents);

    /// <summary>Parts the supplier sells only together or in packs. Every other part is bought by the piece.</summary>
    private static readonly SupplierPack[] Packs =
    [
        new("Stack DIY Kit", "Pilotix (SKU 5201)", OrderUnit.Kit,
        [
            new(DroneBuildConfigurations.FlightController, DroneBuildConfigurations.FlightControllerModel, 1),
            new(DroneBuildConfigurations.SpeedController, DroneBuildConfigurations.SpeedControllerModel, 1)
        ]),
        new(DroneBuildConfigurations.Propeller, DroneBuildConfigurations.PropellerModel, OrderUnit.Pack,
        [
            new(DroneBuildConfigurations.Propeller, DroneBuildConfigurations.PropellerModel, 4)
        ])
    ];

    /// <summary>
    /// Parts with the same name and model become one line; the models of one component stay next to each other. Lines
    /// keep the order in which the components first appear.
    /// </summary>
    public static IReadOnlyList<OrderListItem> Calculate(IEnumerable<OrderListPart> components)
    {
        var parts = components
            .Select(part => part with { Name = part.Name.Trim(), Model = string.IsNullOrWhiteSpace(part.Model) ? null : part.Model.Trim() })
            .GroupBy(part => part.Name, StringComparer.OrdinalIgnoreCase)
            .SelectMany(sameName => sameName.GroupBy(part => part.Model, StringComparer.OrdinalIgnoreCase))
            .Select(same => same.First() with { Quantity = same.Sum(part => part.Quantity) })
            .ToList();

        var items = new List<OrderListItem>();
        var listedPacks = new HashSet<SupplierPack>();
        foreach (var part in parts)
        {
            var pack = Array.Find(Packs, candidate => candidate.Contents.Any(content => IsSamePart(content, part)));
            if (pack is null)
            {
                items.Add(new OrderListItem(part.Name, part.Model, OrderUnit.Piece, part.Quantity, []));
            }
            else if (listedPacks.Add(pack))
            {
                items.Add(ToItem(pack, parts));
            }
        }

        return items;
    }

    /// <summary>Enough packs for the part that needs the most of them; an incomplete pack is rounded up.</summary>
    private static OrderListItem ToItem(SupplierPack pack, List<OrderListPart> parts)
    {
        var needed = parts
            .Select(part => (Part: part, Content: pack.Contents.FirstOrDefault(content => IsSamePart(content, part))))
            .Where(match => match.Content is not null)
            .ToList();
        var quantity = needed.Max(match => (match.Part.Quantity + match.Content!.Quantity - 1) / match.Content.Quantity);
        return new OrderListItem(pack.Name, pack.Model, pack.Unit, quantity, needed.Select(match => match.Part).ToList());
    }

    private static bool IsSamePart(OrderListPart left, OrderListPart right) =>
        string.Equals(left.Name, right.Name, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(left.Model, right.Model, StringComparison.OrdinalIgnoreCase);
}
