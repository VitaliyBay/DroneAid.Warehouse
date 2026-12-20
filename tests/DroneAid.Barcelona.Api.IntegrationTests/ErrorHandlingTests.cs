using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace DroneAid.Barcelona.Api.IntegrationTests;

public sealed class ErrorHandlingTests
{
    /// <summary>Fails the next save with an error that has details that must never reach the client.</summary>
    private sealed class FailingSaveInterceptor : SaveChangesInterceptor
    {
        public bool Armed { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            Armed ? throw new InvalidOperationException("password=hunter2 host=10.0.0.5") : base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <summary>Fails the next save the way PostgreSQL does when two requests insert the same unique value.</summary>
    private sealed class UniqueViolationInterceptor : SaveChangesInterceptor
    {
        public bool Armed { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            Armed
                ? throw new DbUpdateException(
                    "save failed",
                    new PostgresException("duplicate key", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: "IX_drones_NormalizedCode"))
                : base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static StringContent Json(string text) => new(text, Encoding.UTF8, "application/json");

    [Fact]
    public async Task An_unexpected_server_error_is_a_500_in_the_standard_shape_without_details()
    {
        var interceptor = new FailingSaveInterceptor();
        using var factory = new ApiFactory { SaveChangesInterceptor = interceptor };
        var client = factory.CreateClient();
        interceptor.Armed = true;

        var response = await client.PostAsync("/api/drones", Json("""{"code":"DABCN0001","nickname":"Falcon","type":"Digital"}"""));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("hunter2", text);
        Assert.DoesNotContain("10.0.0.5", text);
        var body = await response.ReadJsonAsync();
        Assert.Equal("server.error", body.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("args").GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task A_duplicate_that_slips_past_the_check_is_a_409_not_a_500()
    {
        var interceptor = new UniqueViolationInterceptor();
        using var factory = new ApiFactory { SaveChangesInterceptor = interceptor };
        var client = factory.CreateClient();
        interceptor.Armed = true;

        var response = await client.PostAsync("/api/drones", Json("""{"code":"DABCN0001","nickname":"Falcon","type":"Digital"}"""));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("drone.code.duplicate", (await response.ReadJsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_body_that_is_not_valid_json_gets_the_standard_400()
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateClient().PostAsync("/api/drones", Json("{not json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("request.invalid", body.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("message").GetString()));
    }

    [Fact]
    public async Task An_unknown_enum_value_gets_the_standard_400()
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateClient().PostAsync("/api/drones", Json("""{"code":"DABCN0001","nickname":"Falcon","type":"Hovercraft"}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request.invalid", (await response.ReadJsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_missing_required_field_names_the_field()
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateClient().PostAsync("/api/auth/login", Json("{}"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("request.invalid", body.GetProperty("code").GetString());
        var fields = body.GetProperty("args").GetProperty("fields").EnumerateArray().Select(item => item.GetString()).ToList();
        Assert.Contains("userName", fields);
    }

    [Fact]
    public async Task The_validation_errors_the_controllers_already_return_keep_their_codes()
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateClient().PostAsync("/api/drones", Json("""{"code":"","nickname":"Falcon","type":"Digital"}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("drone.code.required", (await response.ReadJsonAsync()).GetProperty("code").GetString());
    }
}
