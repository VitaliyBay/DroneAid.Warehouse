using System.Net;
using System.Net.Http.Json;
using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Models;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DroneAid.Barcelona.Api.IntegrationTests;

public sealed class AuthenticationTests
{
    private static readonly object ValidLogin = new { userName = TestAuth.AdminUserName, password = TestAuth.AdminPassword };
    private static readonly object WrongPassword = new { userName = TestAuth.AdminUserName, password = "not-the-password" };

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, object body) =>
        await client.PostAsJsonAsync("/api/auth/login", body, ApiFactory.Json);

    [Fact]
    public async Task Only_the_login_logout_donor_and_health_endpoints_are_open_to_anonymous_visitors()
    {
        using var factory = new ApiFactory();

        var open = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .Order()
            .ToList();

        Assert.Equal(
            ["/health", "/health/live", "/health/ready", "/openapi/{documentName}.json", "api/auth/login", "api/auth/logout", "api/donor/access", "api/donor/drone", "api/donor/logout"],
            open);
    }

    [Theory]
    [InlineData("GET", "/api/drones")]
    [InlineData("GET", "/api/drones/summary")]
    [InlineData("GET", "/api/drones/by-code/DABCN0001")]
    [InlineData("POST", "/api/drones")]
    [InlineData("GET", "/api/inventory/stock")]
    [InlineData("GET", "/api/inventory/build-capacity")]
    [InlineData("POST", "/api/inventory/requests")]
    [InlineData("GET", "/api/auth/me")]
    public async Task A_visitor_who_is_not_signed_in_is_refused_with_a_stable_error_code(string method, string url)
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateAnonymousClient().SendAsync(
            new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.required", (await response.ReadJsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_successful_sign_in_sets_a_cookie_scripts_cannot_read_and_other_sites_cannot_send()
    {
        using var factory = new ApiFactory();

        var response = await LoginAsync(factory.CreateAnonymousClient(), ValidLogin);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{SessionService.CookieName}=", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires=", cookie, StringComparison.OrdinalIgnoreCase); // a browser-session cookie
        Assert.DoesNotContain("token", (await response.Content.ReadAsStringAsync()), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_session_cookie_is_marked_secure_outside_the_development_environment_setting()
    {
        using var factory = new ApiFactory();
        using var secure = factory.WithWebHostBuilder(builder => builder.UseSetting("Authentication:SecureCookie", "true"));

        var response = await LoginAsync(secure.CreateClient().WithSession("none"), ValidLogin);

        Assert.Contains("secure", Assert.Single(response.Headers.GetValues("Set-Cookie")), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task After_signing_in_the_browser_stays_signed_in_through_its_cookie()
    {
        using var factory = new ApiFactory();
        var browser = factory.CreateAnonymousClient(); // keeps the cookie from the login response, as a browser does
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);

        await LoginAsync(browser, ValidLogin);
        var me = await browser.GetAsync("/api/auth/me");
        var drones = await browser.GetAsync("/api/drones");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(TestAuth.AdminUserName, (await me.ReadJsonAsync()).GetProperty("userName").GetString());
        Assert.Equal(HttpStatusCode.OK, drones.StatusCode);
    }

    [Fact]
    public async Task Signing_out_ends_the_session_on_the_server_even_for_a_copy_of_the_cookie()
    {
        using var factory = new ApiFactory();
        var token = await TestAuth.StartSessionAsync(factory.Services, TestAuth.AdminUserName);
        var copy = factory.CreateAnonymousClient().WithSession(token);
        Assert.Equal(HttpStatusCode.OK, (await copy.GetAsync("/api/auth/me")).StatusCode);

        var logout = await copy.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await copy.GetAsync("/api/auth/me")).StatusCode);
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<DroneAidDbContext>();
        Assert.False(await database.UserSessions.AnyAsync(item => item.TokenHash == SessionService.Hash(token)));
    }

    [Fact]
    public async Task A_garbage_cookie_is_the_same_as_no_cookie_and_does_not_block_signing_in()
    {
        using var factory = new ApiFactory();
        var browser = factory.CreateAnonymousClient().WithSession("garbage");

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/drones")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(browser, ValidLogin)).StatusCode);
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_user_get_exactly_the_same_answer()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateAnonymousClient();

        var wrong = await LoginAsync(client, WrongPassword);
        var unknown = await LoginAsync(client, new { userName = "nobody-here", password = "not-the-password" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(await wrong.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
        Assert.False(wrong.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_against_the_right_password_until_the_time_is_up()
    {
        var clock = new TestClock();
        using var factory = new ApiFactory { Clock = clock };
        var client = factory.CreateAnonymousClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, WrongPassword)).StatusCode);
        }

        var locked = await LoginAsync(client, ValidLogin);
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Equal("auth.invalid", (await locked.ReadJsonAsync()).GetProperty("code").GetString()); // no hint that it is locked

        clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, ValidLogin)).StatusCode);
    }

    [Fact]
    public async Task A_successful_sign_in_starts_the_count_of_wrong_passwords_again()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateAnonymousClient();

        for (var round = 0; round < 3; round++)
        {
            for (var attempt = 0; attempt < 4; attempt++)
            {
                await LoginAsync(client, WrongPassword);
            }

            Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, ValidLogin)).StatusCode);
        }
    }

    [Fact]
    public async Task A_session_ends_after_the_idle_timeout_but_activity_keeps_it_alive()
    {
        var clock = new TestClock();
        using var factory = new ApiFactory { Clock = clock };
        var browser = factory.CreateAnonymousClient();
        await LoginAsync(browser, ValidLogin);

        for (var hour = 0; hour < 5; hour++)
        {
            clock.Advance(TimeSpan.FromHours(5)); // more than a day in all, but never idle for 8 hours
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/auth/me")).StatusCode);
        }

        clock.Advance(TimeSpan.FromHours(9));
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task A_session_ends_after_its_absolute_lifetime_even_if_it_is_used_all_the_time()
    {
        var clock = new TestClock();
        using var factory = new ApiFactory { Clock = clock };
        var browser = factory.CreateAnonymousClient();
        await LoginAsync(browser, ValidLogin);

        for (var step = 0; step < 23; step++)
        {
            clock.Advance(TimeSpan.FromHours(7)); // never idle for 8 hours, 6 days and 17 hours in all
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/auth/me")).StatusCode);
        }

        clock.Advance(TimeSpan.FromHours(7)); // exactly 7 days after signing in
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Deactivating_an_account_stops_its_open_sessions_and_its_sign_in()
    {
        using var factory = new ApiFactory();
        var browser = factory.CreateAnonymousClient();
        await LoginAsync(browser, ValidLogin);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/drones")).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<DroneAidDbContext>();
            (await database.Users.SingleAsync(user => user.NormalizedUserName == "TEST-ADMIN")).IsActive = false;
            await database.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/drones")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(factory.CreateAnonymousClient(), ValidLogin)).StatusCode);
    }

    [Fact]
    public async Task Changing_data_without_the_request_header_is_refused_even_when_signed_in()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, TestAuth.AdminUserName));
        client.DefaultRequestHeaders.Remove("X-Requested-With");

        var post = await client.PostAsJsonAsync("/api/drones", new { code = "NOHDR-1", nickname = "x", type = "Digital" });
        var read = await client.GetAsync("/api/drones");

        Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);
        Assert.Equal("request.invalid", (await post.ReadJsonAsync()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.OK, read.StatusCode); // reading needs no header
    }

    [Fact]
    public async Task Attempts_on_a_locked_account_are_not_stored_one_by_one()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateAnonymousClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await LoginAsync(client, WrongPassword);
        }

        for (var attempt = 0; attempt < 10; attempt++)
        {
            await LoginAsync(client, WrongPassword); // all refused as locked
        }

        using var scope = factory.Services.CreateScope();
        var events = await scope.ServiceProvider.GetRequiredService<DroneAidDbContext>().AuthAuditEvents.ToListAsync();
        Assert.Equal(5, events.Count); // four failures and the one that locked the account
        Assert.Single(events, item => item.Type == AuthAuditEventTypes.LockedOut);
    }

    [Fact]
    public async Task Too_many_sign_in_requests_in_a_minute_are_refused_before_any_password_is_checked()
    {
        using var factory = new ApiFactory().WithWebHostBuilder(builder => builder.UseSetting("Authentication:LoginRequestsPerMinute", "5"));
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Remove("Cookie");

        var statuses = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < 8; attempt++)
        {
            statuses.Add((await LoginAsync(client, new { userName = "nobody-here", password = "x" })).StatusCode);
        }

        Assert.Equal(5, statuses.Count(status => status == HttpStatusCode.Unauthorized));
        Assert.Equal(3, statuses.Count(status => status == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task Signing_in_again_ends_the_session_the_browser_still_held()
    {
        using var factory = new ApiFactory();
        var token = await TestAuth.StartSessionAsync(factory.Services, TestAuth.AdminUserName);
        var browser = factory.CreateAnonymousClient().WithSession(token);

        await LoginAsync(browser, ValidLogin);

        using var scope = factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<DroneAidDbContext>().UserSessions
            .AnyAsync(item => item.TokenHash == SessionService.Hash(token)));
    }

    [Fact]
    public async Task Sign_ins_sign_outs_and_lockouts_are_recorded_without_the_typed_user_name()
    {
        using var factory = new ApiFactory();
        var browser = factory.CreateAnonymousClient();

        await LoginAsync(browser, new { userName = "typo-with-password-hunter2", password = "x" });
        await LoginAsync(browser, WrongPassword);
        await LoginAsync(browser, ValidLogin);
        await browser.PostAsync("/api/auth/logout", null);

        using var scope = factory.Services.CreateScope();
        var events = await scope.ServiceProvider.GetRequiredService<DroneAidDbContext>().AuthAuditEvents.ToListAsync();
        Assert.Equal(
            [AuthAuditEventTypes.LoginFailed, AuthAuditEventTypes.LoginFailed, AuthAuditEventTypes.LoginSucceeded, AuthAuditEventTypes.Logout],
            events.OrderBy(item => item.AtUtc).ThenBy(item => item.Type == AuthAuditEventTypes.Logout).Select(item => item.Type).ToList());
        Assert.Single(events, item => item.UserId is null); // the unknown name is not kept
    }
}
