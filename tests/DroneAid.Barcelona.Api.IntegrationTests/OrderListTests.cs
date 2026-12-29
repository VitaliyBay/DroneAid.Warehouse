using System.Net;
using System.Text.Json;
using DroneAid.Barcelona.Api.Security;

namespace DroneAid.Barcelona.Api.IntegrationTests;

public sealed class OrderListTests
{
    private static async Task<string> CreateDrone(ApiFactory factory, string code, string type, object? components = null, string status = "ToOrder")
    {
        var response = await factory.PostAsync("/api/drones", new { code, nickname = "Name", type, status, components });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("id").GetString()!;
    }

    private static async Task<JsonElement> OrderList(ApiFactory factory, string query = "")
    {
        var response = await factory.CreateClient().GetAsync("/api/order-list" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static string[] Lines(JsonElement list) =>
        list.GetProperty("items").EnumerateArray()
            .Select(item => $"{item.GetProperty("quantity").GetInt64()} {item.GetProperty("unit").GetString()} {item.GetProperty("name").GetString()} | {item.GetProperty("model").GetString()}")
            .ToArray();

    [Fact]
    public async Task Two_digital_and_one_analog_drone_need_the_parts_of_the_agreed_example()
    {
        using var factory = new ApiFactory();
        await CreateDrone(factory, "A-1", "Digital");
        await CreateDrone(factory, "A-2", "Digital");
        await CreateDrone(factory, "A-3", "Analog");

        var list = await OrderList(factory);

        var lines = Lines(list);
        Assert.Contains("3 Piece Frame | Pilotix PT10 V3 frame (SKU 5769)", lines);
        Assert.Contains("3 Kit Stack DIY Kit | Pilotix (SKU 5201)", lines);
        Assert.Contains("12 Piece Motor | Pilotix 3115 900KV with plastic pipes and plug (SKU 5193)", lines);
        Assert.Contains(lines, line => line.StartsWith("3 Pack Propeller | HQProp", StringComparison.Ordinal));
        Assert.Contains("2 Piece Receiver | Radiomaster BR4 Dual Band Xross Gemini ExpressLRS (SKU HP0157.0086)", lines);
        Assert.Contains("1 Piece Receiver | Pilotix ELRS915 diversity with 2 antennas, PNP (SKU 5202)", lines);
        Assert.Contains("3 Piece Battery | ", lines);
        Assert.DoesNotContain(lines, line => line.Contains("Flight controller", StringComparison.Ordinal));
        Assert.Equal(2, list.GetProperty("digitalCount").GetInt32());
        Assert.Equal(1, list.GetProperty("analogCount").GetInt32());
    }

    [Fact]
    public async Task An_excluded_drone_stays_in_the_list_of_drones_but_is_not_counted()
    {
        using var factory = new ApiFactory();
        await CreateDrone(factory, "A-1", "Digital");
        var ordered = await CreateDrone(factory, "A-2", "Analog");

        var list = await OrderList(factory, $"?excluded={ordered}&excluded={Guid.NewGuid()}");

        Assert.Equal([true, false], list.GetProperty("drones").EnumerateArray().Select(drone => drone.GetProperty("included").GetBoolean()));
        Assert.Equal(0, list.GetProperty("analogCount").GetInt32());
        Assert.Contains("4 Piece Motor | Pilotix 3115 900KV with plastic pipes and plug (SKU 5193)", Lines(list));
        Assert.DoesNotContain(Lines(list), line => line.Contains("ELRS915", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Only_drones_in_to_order_are_listed()
    {
        using var factory = new ApiFactory();
        await CreateDrone(factory, "A-1", "Digital", status: "ToAssemble");
        await CreateDrone(factory, "A-2", "Digital", status: "NeedsRepair");

        var list = await OrderList(factory);

        Assert.Equal(0, list.GetProperty("drones").GetArrayLength());
        Assert.Equal(0, list.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task The_recorded_components_count_not_the_defaults_and_a_drone_without_any_is_marked()
    {
        using var factory = new ApiFactory();
        await CreateDrone(factory, "A-1", "Digital", new[] { new { name = "Receiver", detail = "Own choice", quantity = 1 } });
        await CreateDrone(factory, "A-2", "Digital", Array.Empty<object>());

        var list = await OrderList(factory);

        Assert.Equal(["1 Piece Receiver | Own choice"], Lines(list));
        Assert.Equal([true, false], list.GetProperty("drones").EnumerateArray().Select(drone => drone.GetProperty("hasComponents").GetBoolean()));
    }

    [Fact]
    public async Task It_needs_the_order_list_permission_and_the_drones_permission()
    {
        using var factory = new ApiFactory();

        Assert.Equal(HttpStatusCode.Forbidden, await StatusFor("mentor", [], []));
        Assert.Equal(HttpStatusCode.OK, await StatusFor("buyer", [Permissions.OrderListView], []));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusFor("blind", [Permissions.OrderListView], [Permissions.DronesView]));

        async Task<HttpStatusCode> StatusFor(string name, string[] extra, string[] removed)
        {
            await TestAuth.CreateUserAsync(factory.Services, name, Roles.Mentor, extraPermissions: extra, removedPermissions: removed);
            var client = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, name));
            return (await client.GetAsync("/api/order-list")).StatusCode;
        }
    }
}
