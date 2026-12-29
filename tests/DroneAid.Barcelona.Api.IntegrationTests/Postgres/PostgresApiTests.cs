using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;

namespace DroneAid.Barcelona.Api.IntegrationTests.Postgres;

/// <summary>The real API over real PostgreSQL: what only the database itself enforces.</summary>
public sealed class PostgresApiTests
{
    private static WebApplicationFactory<Program> CreateFactory(TestDatabase database) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DroneAidDatabase", database.ConnectionString);
            builder.UseTestAdministrator();
        });

    [PostgresFact]
    public async Task The_app_starts_on_a_new_database_and_serves_drones()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var factory = CreateFactory(database);
        using var client = await factory.CreateSignedInClientAsync();

        var health = await client.GetAsync("/health");
        var created = await client.PostAsJsonAsync("/api/drones", new { code = "PG-0001", nickname = "Pg", type = "Digital" }, ApiFactory.Json);
        var found = await client.GetAsync("/api/drones/by-code/pg-0001");

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var drone = await found.Content.ReadFromJsonAsync<JsonElement>(ApiFactory.Json);
        Assert.True(drone.GetProperty("components").GetArrayLength() > 0);
    }

    [PostgresFact]
    public async Task The_next_code_is_read_from_the_drones_in_the_database()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var factory = CreateFactory(database);
        using var client = await factory.CreateSignedInClientAsync();
        await client.PostAsJsonAsync("/api/drones", new { code = "dabcn0021", nickname = "One", type = "Analog" }, ApiFactory.Json);
        await client.PostAsJsonAsync("/api/drones", new { code = "PG-0900", nickname = "Two", type = "Analog" }, ApiFactory.Json);

        var next = await client.GetFromJsonAsync<JsonElement>("/api/drones/next-code", ApiFactory.Json);

        Assert.Equal("DABCN0022", next.GetProperty("code").GetString());
    }

    [PostgresFact]
    public async Task Drones_without_a_nickname_are_stored_and_searched()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var factory = CreateFactory(database);
        using var client = await factory.CreateSignedInClientAsync();
        var created = await client.PostAsJsonAsync("/api/drones", new { code = "PG-0100", type = "Analog", status = "ToAssemble" }, ApiFactory.Json);
        await client.PostAsJsonAsync("/api/drones", new { code = "PG-0101", nickname = "Falcon", type = "Analog" }, ApiFactory.Json);

        var found = await client.GetFromJsonAsync<JsonElement>("/api/drones?search=falc", ApiFactory.Json);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("PG-0101", Assert.Single(found.EnumerateArray()).GetProperty("code").GetString());
        Assert.Equal(1, await database.ScalarAsync<long>("""SELECT count(*) FROM drones WHERE "Nickname" IS NULL AND "Status" = 'ToAssemble'"""));
    }

    [PostgresFact]
    public async Task The_database_refuses_two_drones_with_the_same_code_in_different_case()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var factory = CreateFactory(database);
        using var client = await factory.CreateSignedInClientAsync();
        await client.PostAsJsonAsync("/api/drones", new { code = "PG-0002", nickname = "One", type = "Analog" }, ApiFactory.Json);

        var duplicate = await client.PostAsJsonAsync("/api/drones", new { code = "pg-0002", nickname = "Two", type = "Analog" }, ApiFactory.Json);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(1, await database.ScalarAsync<long>("SELECT count(*) FROM drones"));
    }

    [PostgresFact]
    public async Task Wrong_passwords_sent_at_the_same_time_still_lock_the_account()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var factory = CreateFactory(database);
        var bodies = Enumerable.Range(0, 20)
            .Select(_ => new { userName = TestAuth.AdminUserName, password = "not-the-password" })
            .ToList();

        // Each attempt reads the row, spends a few hundred milliseconds on the password hash, then writes the count.
        var results = await Task.WhenAll(bodies.Select(async body =>
        {
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Requested-With", TestAuth.RequestGuardValue);
            return await client.PostAsJsonAsync("/api/auth/login", body);
        }));

        Assert.All(results, response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
        using var checkClient = factory.CreateClient();
        checkClient.DefaultRequestHeaders.Add("X-Requested-With", TestAuth.RequestGuardValue);
        var right = await checkClient.PostAsJsonAsync("/api/auth/login", new { userName = TestAuth.AdminUserName, password = TestAuth.AdminPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, right.StatusCode); // locked, even for the right password
    }

    [PostgresFact]
    public async Task Readiness_fails_with_503_when_the_database_is_gone_but_liveness_stays_up()
    {
        var database = await TestDatabase.CreateAsync();
        using var factory = CreateFactory(database);
        using var client = factory.CreateClient(); // a monitor has no account
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);

        await database.DisposeAsync();

        var ready = await client.GetAsync("/health/ready");
        var live = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        var body = await ready.Content.ReadAsStringAsync();
        Assert.Contains("unhealthy", body);
        Assert.DoesNotContain("droneaid_test_", body);
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
    }
}
