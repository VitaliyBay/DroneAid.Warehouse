using System.Net;
using System.Net.Http.Json;

namespace DroneAid.Barcelona.Api.IntegrationTests;

public sealed class HealthAndAuthenticationTests
{
    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("healthy", (await response.ReadJsonAsync()).GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Every_health_endpoint_answers_200_when_the_app_and_database_are_up(string url)
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("healthy", (await response.ReadJsonAsync()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Readiness_lists_the_database_check_and_liveness_does_not()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();

        var ready = await (await client.GetAsync("/health/ready")).ReadJsonAsync();
        var live = await (await client.GetAsync("/health/live")).ReadJsonAsync();

        Assert.Equal("healthy", ready.GetProperty("checks").GetProperty("database").GetString());
        Assert.False(live.TryGetProperty("checks", out _));
    }

    [Fact]
    public async Task Login_succeeds_for_the_configured_administrator_ignoring_case_and_padding()
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateAnonymousClient().PostAsJsonAsync(
            "/api/auth/login",
            new { userName = $" {TestAuth.AdminUserName.ToUpperInvariant()} ", password = TestAuth.AdminPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal(TestAuth.AdminUserName, body.GetProperty("userName").GetString());
        Assert.Equal("SuperAdmin", body.GetProperty("role").GetString());
        Assert.Equal(5, body.GetProperty("permissions").GetArrayLength());
        Assert.False(body.GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task Login_rejects_a_wrong_password_with_a_stable_error_code()
    {
        using var factory = new ApiFactory();

        var response = await factory.PostAsync("/api/auth/login", new { userName = TestAuth.AdminUserName, password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.invalid", (await response.ReadJsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Login_rejects_an_unknown_user()
    {
        using var factory = new ApiFactory();

        var response = await factory.PostAsync("/api/auth/login", new { userName = "nobody", password = TestAuth.AdminPassword });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_rejects_a_request_without_a_password()
    {
        using var factory = new ApiFactory();

        var response = await factory.PostAsync("/api/auth/login", new { userName = TestAuth.AdminUserName });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
