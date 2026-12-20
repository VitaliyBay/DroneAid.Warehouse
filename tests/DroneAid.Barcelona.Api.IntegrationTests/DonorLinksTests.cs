using System.Net;
using System.Net.Http.Json;
using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Models;
using DroneAid.Barcelona.Api.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DroneAid.Barcelona.Api.IntegrationTests;

public sealed class DonorLinksTests
{
    private sealed record Link(Guid Id, string Token, string Passcode);

    private static async Task<Guid> CreateDroneAsync(HttpClient staff, string code, string nickname = "Falcon")
    {
        var response = await staff.PostAsJsonAsync("/api/drones", new { code, nickname, type = "Digital" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.ReadJsonAsync()).GetProperty("id").GetGuid();
        await staff.PostAsJsonAsync($"/api/drones/{id}/issues", new { title = "Secret internal issue", description = "Do not show", status = "Open" });
        await staff.PostAsJsonAsync($"/api/drones/{id}/videos", new { url = "https://example.com/flight", label = "First flight" });
        return id;
    }

    private static async Task<Link> CreateLinkAsync(HttpClient staff, Guid droneId, string? passcode = "donor-passcode", int? days = null)
    {
        var response = await staff.PostAsJsonAsync($"/api/drones/{droneId}/donor-links", new { passcode, validDays = days });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.ReadJsonAsync();
        var path = body.GetProperty("path").GetString()!;
        Assert.StartsWith("/donor/", path, StringComparison.Ordinal);
        return new Link(body.GetProperty("link").GetProperty("id").GetGuid(), path["/donor/".Length..], body.GetProperty("passcode").GetString()!);
    }

    private static HttpRequestMessage WithLink(Link link, string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("X-Donor-Link", link.Token);
        return request;
    }

    private static Task<HttpResponseMessage> AccessAsync(HttpClient client, string token, string passcode) =>
        client.PostAsJsonAsync("/api/donor/access", new { token, passcode });

    /// <summary>A donor's browser: no staff session, only the donor cookie the API set.</summary>
    private static async Task<HttpClient> DonorBrowserAsync(ApiFactory factory, Link link)
    {
        var client = factory.CreateAnonymousClient();
        var response = await AccessAsync(client, link.Token, link.Passcode);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("da_donor=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/donor", cookie, StringComparison.OrdinalIgnoreCase);
        client.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);
        return client;
    }

    [Fact]
    public async Task A_new_link_shows_its_path_and_passcode_once_and_stores_only_hashes()
    {
        using var factory = new ApiFactory();
        var staff = factory.CreateClient();
        var drone = await CreateDroneAsync(staff, "DON-1");

        var link = await CreateLinkAsync(staff, drone, passcode: null); // the API makes a passcode

        Assert.Equal(8, link.Passcode.Length);
        var list = await (await staff.GetAsync($"/api/drones/{drone}/donor-links")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(link.Token, list, StringComparison.Ordinal);
        Assert.DoesNotContain(link.Passcode, list, StringComparison.Ordinal);
        Assert.Contains("\"status\":\"Active\"", list, StringComparison.Ordinal);
        using var scope = factory.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<DroneAidDbContext>().DonorLinks.SingleAsync();
        Assert.NotEqual(link.Token, stored.TokenHash);
        Assert.DoesNotContain(link.Passcode, stored.PasscodeHash, StringComparison.Ordinal);
        Assert.True(stored.ExpiresAtUtc > DateTimeOffset.UtcNow.AddDays(29));
    }

    [Fact]
    public async Task A_donor_with_the_right_passcode_sees_one_drone_and_nothing_internal()
    {
        using var factory = new ApiFactory();
        var staff = factory.CreateClient();
        var drone = await CreateDroneAsync(staff, "DON-2");
        await CreateDroneAsync(staff, "OTHER-1", "Other drone");
        var link = await CreateLinkAsync(staff, drone);
        var donor = await DonorBrowserAsync(factory, link);

        var response = await donor.SendAsync(WithLink(link, "/api/donor/drone"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        var body = await response.ReadJsonAsync();
        Assert.Equal("DON-2", body.GetProperty("code").GetString());
        Assert.Equal("Falcon", body.GetProperty("nickname").GetString());
        Assert.Equal(1, body.GetProperty("videos").GetArrayLength());
        Assert.DoesNotContain("issue", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Secret internal", text, StringComparison.Ordinal);
        Assert.DoesNotContain("OTHER-1", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"id\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_wrong_passcode_an_unknown_link_an_expired_and_a_revoked_one_look_exactly_the_same()
    {
        var clock = new TestClock();
        using var factory = new ApiFactory { Clock = clock };
        var staff = factory.CreateClient();
        var drone = await CreateDroneAsync(staff, "DON-3");
        var good = await CreateLinkAsync(staff, drone);
        var revoked = await CreateLinkAsync(staff, drone);
        var expiring = await CreateLinkAsync(staff, drone, days: 1);
        await staff.PostAsync($"/api/donor-links/{revoked.Id}/revoke", null);
        clock.Advance(TimeSpan.FromDays(2));
        var donor = factory.CreateAnonymousClient();

        var answers = new[]
        {
            await AccessAsync(donor, good.Token, "not-the-passcode"),
            await AccessAsync(donor, "no-such-token", good.Passcode),
            await AccessAsync(donor, revoked.Token, revoked.Passcode),
            await AccessAsync(donor, expiring.Token, expiring.Passcode)
        };

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode));
        var bodies = await Task.WhenAll(answers.Select(answer => answer.Content.ReadAsStringAsync()));
        Assert.Single(bodies.Distinct());
        Assert.Contains("donor.invalid", bodies[0], StringComparison.Ordinal);
        Assert.All(answers, answer => Assert.False(answer.Headers.Contains("Set-Cookie")));
    }

    [Fact]
    public async Task Five_wrong_passcodes_block_the_link_for_fifteen_minutes_even_for_the_right_passcode()
    {
        var clock = new TestClock();
        using var factory = new ApiFactory { Clock = clock };
        var staff = factory.CreateClient();
        var link = await CreateLinkAsync(staff, await CreateDroneAsync(staff, "DON-4"));
        var donor = factory.CreateAnonymousClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await AccessAsync(donor, link.Token, "wrong-passcode");
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await AccessAsync(donor, link.Token, link.Passcode)).StatusCode);
        var status = await (await staff.GetAsync($"/api/drones/{(await ListAsync(staff, link))}/donor-links")).Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"Blocked\"", status, StringComparison.Ordinal);

        clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(HttpStatusCode.NoContent, (await AccessAsync(donor, link.Token, link.Passcode)).StatusCode);
    }

    private static async Task<Guid> ListAsync(HttpClient staff, Link link)
    {
        var drones = await (await staff.GetAsync("/api/drones")).ReadJsonAsync();
        foreach (var drone in drones.EnumerateArray())
        {
            var id = drone.GetProperty("id").GetGuid();
            var list = await (await staff.GetAsync($"/api/drones/{id}/donor-links")).ReadJsonAsync();
            if (list.EnumerateArray().Any(item => item.GetProperty("id").GetGuid() == link.Id))
            {
                return id;
            }
        }

        throw new InvalidOperationException("link not found");
    }

    [Fact]
    public async Task Changing_the_passcode_lifts_a_block_ends_open_sessions_and_the_old_passcode_stops_working()
    {
        using var factory = new ApiFactory();
        var staff = factory.CreateClient();
        var link = await CreateLinkAsync(staff, await CreateDroneAsync(staff, "DON-5"));
        var open = await DonorBrowserAsync(factory, link);
        var other = factory.CreateAnonymousClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await AccessAsync(other, link.Token, "wrong-passcode");
        }

        var change = await staff.PutAsJsonAsync($"/api/donor-links/{link.Id}/passcode", new { passcode = "a-new-passcode" });

        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await open.SendAsync(WithLink(link, "/api/donor/drone"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await AccessAsync(other, link.Token, link.Passcode)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AccessAsync(other, link.Token, "a-new-passcode")).StatusCode);
        var tooShort = await staff.PutAsJsonAsync($"/api/donor-links/{link.Id}/passcode", new { passcode = "123" });
        Assert.Equal("donor.passcodeTooShort", (await tooShort.ReadJsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Revoking_ends_the_donors_session_at_once_and_a_revoked_link_cannot_be_renewed()
    {
        using var factory = new ApiFactory();
        var staff = factory.CreateClient();
        var link = await CreateLinkAsync(staff, await CreateDroneAsync(staff, "DON-6"));
        var donor = await DonorBrowserAsync(factory, link);

        Assert.Equal(HttpStatusCode.OK, (await staff.PostAsync($"/api/donor-links/{link.Id}/revoke", null)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await donor.SendAsync(WithLink(link, "/api/donor/drone"))).StatusCode);
        var renew = await staff.PostAsJsonAsync($"/api/donor-links/{link.Id}/renew", new { });
        Assert.Equal(HttpStatusCode.Conflict, renew.StatusCode);
        Assert.Equal("donor.linkRevoked", (await renew.ReadJsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task An_expired_link_can_be_renewed_and_works_again()
    {
        var clock = new TestClock();
        using var factory = new ApiFactory { Clock = clock };
        var staff = factory.CreateClient();
        var link = await CreateLinkAsync(staff, await CreateDroneAsync(staff, "DON-7"), days: 1);
        clock.Advance(TimeSpan.FromDays(3));
        Assert.Equal(HttpStatusCode.Unauthorized, (await AccessAsync(factory.CreateAnonymousClient(), link.Token, link.Passcode)).StatusCode);

        var freshStaff = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, TestAuth.AdminUserName));
        var renew = await freshStaff.PostAsJsonAsync($"/api/donor-links/{link.Id}/renew", new { validDays = 30 }); // a fresh staff session: the old one idled out

        Assert.Equal(HttpStatusCode.OK, renew.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AccessAsync(factory.CreateAnonymousClient(), link.Token, link.Passcode)).StatusCode);
    }

    [Fact]
    public async Task A_donor_session_lasts_two_hours()
    {
        var clock = new TestClock();
        using var factory = new ApiFactory { Clock = clock };
        var staff = factory.CreateClient();
        var link = await CreateLinkAsync(staff, await CreateDroneAsync(staff, "DON-8"));
        var donor = await DonorBrowserAsync(factory, link);

        clock.Advance(TimeSpan.FromMinutes(110));
        Assert.Equal(HttpStatusCode.OK, (await donor.SendAsync(WithLink(link, "/api/donor/drone"))).StatusCode);
        clock.Advance(TimeSpan.FromMinutes(11));
        Assert.Equal(HttpStatusCode.Unauthorized, (await donor.SendAsync(WithLink(link, "/api/donor/drone"))).StatusCode);
    }

    [Fact]
    public async Task A_donor_session_opens_nothing_of_the_staff_api_and_a_staff_session_is_not_a_donor_session()
    {
        using var factory = new ApiFactory();
        var staff = factory.CreateClient();
        var link = await CreateLinkAsync(staff, await CreateDroneAsync(staff, "DON-9"));
        var donor = await DonorBrowserAsync(factory, link);
        var donorCookie = donor.DefaultRequestHeaders.GetValues("Cookie").Single();
        string[] staffUrls = ["/api/drones", "/api/inventory/stock", "/api/users", "/api/auth/me"];

        foreach (var url in staffUrls)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await donor.GetAsync(url)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.SendAsync(WithLink(link, "/api/donor/drone"))).StatusCode);
        Assert.StartsWith("da_donor=", donorCookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Signing_out_ends_the_donor_session()
    {
        using var factory = new ApiFactory();
        var staff = factory.CreateClient();
        var link = await CreateLinkAsync(staff, await CreateDroneAsync(staff, "DON-10"));
        var donor = await DonorBrowserAsync(factory, link);

        Assert.Equal(HttpStatusCode.NoContent, (await donor.PostAsync("/api/donor/logout", null)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await donor.SendAsync(WithLink(link, "/api/donor/drone"))).StatusCode);
    }

    [Fact]
    public async Task A_session_answers_only_for_the_link_it_was_made_for()
    {
        using var factory = new ApiFactory();
        var staff = factory.CreateClient();
        var linkA = await CreateLinkAsync(staff, await CreateDroneAsync(staff, "DON-A", "Drone A"));
        var linkB = await CreateLinkAsync(staff, await CreateDroneAsync(staff, "DON-B", "Drone B"));
        var donor = await DonorBrowserAsync(factory, linkA);

        Assert.Equal(HttpStatusCode.OK, (await donor.SendAsync(WithLink(linkA, "/api/donor/drone"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await donor.SendAsync(WithLink(linkB, "/api/donor/drone"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await donor.GetAsync("/api/donor/drone")).StatusCode); // no link named
    }

    [Fact]
    public async Task Only_people_with_donor_links_manage_can_create_links_and_view_only_mentors_cannot()
    {
        using var factory = new ApiFactory();
        var drone = await CreateDroneAsync(factory.CreateClient(), "DON-11");
        await TestAuth.CreateUserAsync(factory.Services, "viewer", Roles.MentorViewer);
        await TestAuth.CreateUserAsync(factory.Services, "mentor", Roles.Mentor);
        var viewer = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, "viewer"));
        var mentor = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, "mentor"));

        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync($"/api/drones/{drone}/donor-links", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync($"/api/drones/{drone}/donor-links")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await mentor.PostAsJsonAsync($"/api/drones/{drone}/donor-links", new { })).StatusCode);
    }

    [Fact]
    public async Task Link_changes_and_donor_access_are_audited_without_secrets()
    {
        using var factory = new ApiFactory();
        var staff = factory.CreateClient();
        var link = await CreateLinkAsync(staff, await CreateDroneAsync(staff, "DON-12"));
        await DonorBrowserAsync(factory, link);
        await staff.PutAsJsonAsync($"/api/donor-links/{link.Id}/passcode", new { passcode = "another-passcode" });
        await staff.PostAsync($"/api/donor-links/{link.Id}/revoke", null);

        using var scope = factory.Services.CreateScope();
        var events = await scope.ServiceProvider.GetRequiredService<DroneAidDbContext>().AuthAuditEvents
            .Where(item => item.Type.StartsWith("Donor")).ToListAsync();

        Assert.Equal(
            ["DonorAccess", "DonorLinkCreated", "DonorLinkRevoked", "DonorPasscodeChanged"],
            events.Select(item => item.Type).Order().ToArray());
        Assert.All(events, item => Assert.DoesNotContain(link.Token, item.Detail ?? string.Empty, StringComparison.Ordinal));
        Assert.All(events, item => Assert.DoesNotContain(link.Passcode, item.Detail ?? string.Empty, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Creating_a_link_for_a_missing_drone_or_with_bad_input_is_refused()
    {
        using var factory = new ApiFactory();
        var staff = factory.CreateClient();
        var drone = await CreateDroneAsync(staff, "DON-13");

        Assert.Equal(HttpStatusCode.NotFound, (await staff.PostAsJsonAsync($"/api/drones/{Guid.NewGuid()}/donor-links", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await staff.PostAsJsonAsync($"/api/drones/{drone}/donor-links", new { validDays = 0 })).StatusCode);
        var tooShort = await staff.PostAsJsonAsync($"/api/drones/{drone}/donor-links", new { passcode = "abc" });
        Assert.Equal("donor.passcodeTooShort", (await tooShort.ReadJsonAsync()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await staff.PostAsync($"/api/donor-links/{Guid.NewGuid()}/revoke", null)).StatusCode);
    }
}
