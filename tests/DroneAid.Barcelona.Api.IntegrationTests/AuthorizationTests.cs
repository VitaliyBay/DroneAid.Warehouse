using System.Net;
using System.Net.Http.Json;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace DroneAid.Barcelona.Api.IntegrationTests;

/// <summary>Every endpoint against every role: the permission each one asks for is the only thing that lets a call through.</summary>
public sealed class AuthorizationTests
{
    private static readonly string Id = Guid.NewGuid().ToString();

    /// <summary>Method, URL and the permission the endpoint requires.</summary>
    public static readonly (string Method, string Url, string Permission)[] Endpoints =
    [
        ("GET", "/api/drones", Permissions.DronesView),
        ("GET", "/api/drones/summary", Permissions.DronesView),
        ("GET", "/api/drones/default-components/Digital", Permissions.DronesView),
        ("GET", "/api/drones/component-catalog", Permissions.DronesView),
        ("GET", $"/api/drones/{Id}", Permissions.DronesView),
        ("GET", "/api/drones/by-code/DABCN0001", Permissions.DronesView),
        ("GET", "/api/drones/next-code", Permissions.DronesEdit),
        ("POST", "/api/drones", Permissions.DronesEdit),
        ("PUT", $"/api/drones/{Id}", Permissions.DronesEdit),
        ("PUT", $"/api/drones/{Id}/components", Permissions.DronesEdit),
        ("POST", $"/api/drones/{Id}/issues", Permissions.DronesEdit),
        ("PUT", $"/api/drones/{Id}/issues/{Id}", Permissions.DronesEdit),
        ("POST", $"/api/drones/{Id}/videos", Permissions.DronesEdit),
        ("PUT", $"/api/drones/{Id}/videos/{Id}", Permissions.DronesEdit),
        ("DELETE", $"/api/drones/{Id}/videos/{Id}", Permissions.DronesEdit),
        ("GET", "/api/order-list", Permissions.OrderListView),
        ("GET", "/api/inventory/component-types", Permissions.StockView),
        ("GET", "/api/inventory/build-capacity", Permissions.StockView),
        ("GET", "/api/inventory/drone-requests", Permissions.StockView),
        ("GET", "/api/inventory/stock", Permissions.StockView),
        ("GET", "/api/inventory/requests", Permissions.StockView),
        ("POST", "/api/inventory/drone-requests", Permissions.StockManage),
        ("POST", "/api/inventory/component-types", Permissions.StockManage),
        ("POST", "/api/inventory/stock/receipts", Permissions.StockManage),
        ("POST", $"/api/inventory/stock/{Id}/adjustments", Permissions.StockManage),
        ("POST", "/api/inventory/requests", Permissions.StockManage),
        ("POST", $"/api/inventory/requests/{Id}/submit", Permissions.StockManage),
        ("POST", $"/api/inventory/requests/{Id}/approve", Permissions.StockManage),
        ("POST", $"/api/inventory/requests/{Id}/order", Permissions.StockManage),
        ("POST", $"/api/inventory/requests/{Id}/receipts", Permissions.StockManage),
        ("GET", $"/api/drones/{Id}/donor-links", Permissions.DonorLinksManage),
        ("POST", $"/api/drones/{Id}/donor-links", Permissions.DonorLinksManage),
        ("POST", $"/api/donor-links/{Id}/renew", Permissions.DonorLinksManage),
        ("POST", $"/api/donor-links/{Id}/revoke", Permissions.DonorLinksManage),
        ("PUT", $"/api/donor-links/{Id}/passcode", Permissions.DonorLinksManage),
        ("GET", "/api/users", Permissions.UsersManage),
        ("GET", "/api/users/roles", Permissions.UsersManage),
        ("POST", "/api/users", Permissions.UsersManage),
        ("PUT", $"/api/users/{Id}", Permissions.UsersManage),
        ("POST", $"/api/users/{Id}/reset-password", Permissions.UsersManage)
    ];

    private static async Task<HttpStatusCode> CallAsync(HttpClient client, string method, string url) =>
        (await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) })).StatusCode;

    private static async Task<List<string>> ForbiddenCallsAsync(HttpClient client) =>
        (await Task.WhenAll(Endpoints.Select(async endpoint =>
            (endpoint, status: await CallAsync(client, endpoint.Method, endpoint.Url)))))
            .Where(result => result.status == HttpStatusCode.Forbidden)
            .Select(result => $"{result.endpoint.Method} {result.endpoint.Url}")
            .Order()
            .ToList();

    private static List<string> ExpectedForbidden(IEnumerable<string> permissions) =>
        Endpoints.Where(endpoint => !permissions.Contains(endpoint.Permission))
            .Select(endpoint => $"{endpoint.Method} {endpoint.Url}")
            .Order()
            .ToList();

    private static async Task<HttpClient> ClientForAsync(ApiFactory factory, string name, string role,
        string[]? extra = null, string[]? removed = null)
    {
        await TestAuth.CreateUserAsync(factory.Services, name, role, extraPermissions: extra, removedPermissions: removed);
        return factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, name));
    }

    [Fact]
    public async Task The_super_administrator_may_call_everything()
    {
        using var factory = new ApiFactory();

        Assert.Empty(await ForbiddenCallsAsync(factory.CreateClient()));
    }

    [Theory]
    [InlineData(Roles.Mentor)]
    [InlineData(Roles.MentorViewer)]
    public async Task A_role_may_call_exactly_the_endpoints_its_permissions_allow(string role)
    {
        using var factory = new ApiFactory();
        var client = await ClientForAsync(factory, "person", role);

        Assert.Equal(ExpectedForbidden(Roles.PermissionsOf(role)), await ForbiddenCallsAsync(client));
    }

    [Fact]
    public void A_mentor_can_change_drones_but_not_the_warehouse_or_accounts()
    {
        var mentor = Roles.PermissionsOf(Roles.Mentor);

        Assert.Contains(Permissions.DronesEdit, mentor);
        Assert.Contains(Permissions.StockView, mentor);
        Assert.DoesNotContain(Permissions.StockManage, mentor);
        Assert.DoesNotContain(Permissions.UsersManage, mentor);
    }

    [Fact]
    public async Task An_extra_permission_opens_exactly_its_endpoints_and_a_removed_one_closes_them()
    {
        using var factory = new ApiFactory();
        var viewerWithEdit = await ClientForAsync(factory, "viewer-plus", Roles.MentorViewer, extra: [Permissions.DronesEdit]);
        var mentorWithoutEdit = await ClientForAsync(factory, "mentor-minus", Roles.Mentor, removed: [Permissions.DronesEdit]);

        var viewerPermissions = Roles.Effective(Roles.MentorViewer, [Permissions.DronesEdit], []);
        var mentorPermissions = Roles.Effective(Roles.Mentor, [], [Permissions.DronesEdit]);

        Assert.Equal(ExpectedForbidden(viewerPermissions), await ForbiddenCallsAsync(viewerWithEdit));
        Assert.Equal(ExpectedForbidden(mentorPermissions), await ForbiddenCallsAsync(mentorWithoutEdit));
        Assert.DoesNotContain("POST /api/drones", ExpectedForbidden(viewerPermissions));
        Assert.Contains("POST /api/drones", ExpectedForbidden(mentorPermissions));
    }

    [Fact]
    public async Task Overrides_on_a_super_administrator_change_nothing()
    {
        using var factory = new ApiFactory();
        var client = await ClientForAsync(factory, "boss", Roles.SuperAdmin, removed: Permissions.All.ToArray());

        Assert.Empty(await ForbiddenCallsAsync(client));
    }

    [Fact]
    public async Task A_signed_in_account_with_an_unknown_role_can_do_nothing_but_see_who_it_is()
    {
        using var factory = new ApiFactory();
        var client = await ClientForAsync(factory, "ghost", "NoSuchRole");

        Assert.Equal(ExpectedForbidden([]), await ForbiddenCallsAsync(client));
        var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(0, (await me.ReadJsonAsync()).GetProperty("permissions").GetArrayLength());
    }

    [Fact]
    public async Task A_forbidden_answer_has_a_stable_error_code_and_reveals_nothing()
    {
        using var factory = new ApiFactory();
        var client = await ClientForAsync(factory, "viewer", Roles.MentorViewer);

        var response = await client.PostAsJsonAsync("/api/drones", new { code = "X-1", nickname = "x", type = "Digital" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("auth.forbidden", body.GetProperty("code").GetString());
        Assert.DoesNotContain("drones.edit", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_change_of_role_takes_effect_on_the_next_request_without_signing_in_again()
    {
        using var factory = new ApiFactory();
        var id = await TestAuth.CreateUserAsync(factory.Services, "growing", Roles.MentorViewer);
        var token = await TestAuth.StartSessionAsync(factory.Services, "growing");
        var person = factory.CreateAnonymousClient().WithSession(token);
        var create = new { code = "ROLE-1", nickname = "x", type = "Digital" };
        Assert.Equal(HttpStatusCode.Forbidden, (await person.PostAsJsonAsync("/api/drones", create)).StatusCode);

        var update = await factory.CreateClient().PutAsJsonAsync(
            $"/api/users/{id}", new { role = Roles.Mentor, isActive = true, extraPermissions = Array.Empty<string>(), removedPermissions = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await person.PostAsJsonAsync("/api/drones", create)).StatusCode);
    }

    [Fact]
    public async Task Every_endpoint_of_the_api_names_the_permission_it_needs()
    {
        using var factory = new ApiFactory();

        var withoutPermission = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith("api/", StringComparison.Ordinal))
            .Where(endpoint => !endpoint.RoutePattern.RawText!.StartsWith("api/auth/", StringComparison.Ordinal))
            .Where(endpoint => !endpoint.RoutePattern.RawText!.StartsWith("api/donor/", StringComparison.Ordinal))
            .Where(endpoint => !endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .Any(data => data.Policy is not null && Permissions.All.Contains(data.Policy)))
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .ToList();

        Assert.Empty(withoutPermission);
    }
}
