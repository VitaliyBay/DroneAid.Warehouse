using Microsoft.AspNetCore.Hosting;
using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DroneAid.Barcelona.Api.IntegrationTests;

/// <summary>
/// The administrator every test host is configured with, and a way to give a test client a real session
/// (created by the same code a sign-in uses) without going through the login form each time.
/// </summary>
public static class TestAuth
{
    public const string AdminUserName = "test-admin";
    public const string AdminPassword = "test-admin-password-12";
    public const string RequestGuardValue = "tests";

    public static IWebHostBuilder UseTestAdministrator(this IWebHostBuilder builder) =>
        builder
            .UseSetting("Admin:UserName", AdminUserName)
            .UseSetting("Admin:Password", AdminPassword);

    /// <summary>Starts a session for a user and returns the token to put in the session cookie.</summary>
    public static async Task<string> StartSessionAsync(IServiceProvider services, string userName)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<DroneAidDbContext>();
        var normalized = userName.ToUpperInvariant();
        var user = await database.Users.SingleAsync(item => item.NormalizedUserName == normalized);
        return await scope.ServiceProvider.GetRequiredService<SessionService>().CreateAsync(user, CancellationToken.None);
    }

    /// <summary>Makes a client look like a browser that is signed in with this token.</summary>
    public static HttpClient WithSession(this HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Remove("Cookie");
        client.DefaultRequestHeaders.Add("Cookie", $"{SessionService.CookieName}={token}");
        return client;
    }

    /// <summary>A client for a host that is not an <see cref="ApiFactory" /> (for example one over real PostgreSQL).</summary>
    public static async Task<HttpClient> CreateSignedInClientAsync<T>(this WebApplicationFactory<T> factory)
        where T : class
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Requested-With", RequestGuardValue);
        return client.WithSession(await StartSessionAsync(factory.Services, AdminUserName));
    }
}
