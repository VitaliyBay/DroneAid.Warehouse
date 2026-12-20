using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DroneAid.Barcelona.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DroneAid.Barcelona.Api.IntegrationTests;

/// <summary>
/// Hosts the real API pipeline (routing, model binding, JSON, controllers, seeding) over an
/// isolated in-memory database, so every test starts from the same seeded state.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string databaseName = Guid.NewGuid().ToString();

    /// <summary>Optional hook on every save, for tests that need the database to fail.</summary>
    public ISaveChangesInterceptor? SaveChangesInterceptor { get; init; }

    /// <summary>Optional clock, so a test can move time forward (session expiry, lockout).</summary>
    public TimeProvider? Clock { get; init; }

    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DroneAidDatabase", "Host=not-used");
        builder.UseTestAdministrator();
        builder.ConfigureServices(services =>
        {
            foreach (var descriptor in services
                         .Where(item => item.ServiceType == typeof(DbContextOptions<DroneAidDbContext>)
                             || item.ServiceType == typeof(IDbContextOptionsConfiguration<DroneAidDbContext>))
                         .ToList())
            {
                services.Remove(descriptor);
            }

            if (Clock is not null)
            {
                services.AddSingleton(Clock);
            }

            services.AddDbContext<DroneAidDbContext>(options =>
            {
                options.UseInMemoryDatabase(databaseName);
                if (SaveChangesInterceptor is not null)
                {
                    options.AddInterceptors(SaveChangesInterceptor);
                }
            });
        });
    }

    /// <summary>Every client is signed in as the test administrator unless it is made with <see cref="CreateAnonymousClient" />.</summary>
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Add("X-Requested-With", TestAuth.RequestGuardValue);
        adminToken ??= TestAuth.StartSessionAsync(Services, TestAuth.AdminUserName).GetAwaiter().GetResult();
        client.WithSession(adminToken);
    }

    private string? adminToken;

    /// <summary>A browser that has not signed in (it still sends the header a real page sends).</summary>
    public HttpClient CreateAnonymousClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Remove("Cookie");
        return client;
    }

    public Task<HttpResponseMessage> PostAsync<T>(string url, T body) =>
        CreateClient().PostAsJsonAsync(url, body, Json);

    public Task<HttpResponseMessage> PutAsync<T>(string url, T body) =>
        CreateClient().PutAsJsonAsync(url, body, Json);
}

public static class HttpExtensions
{
    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(ApiFactory.Json);
}
