using System.Text.Json;
using DroneAid.Barcelona.Api.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Microsoft.Extensions.DependencyInjection;

public static class HealthConfiguration
{
    private const string Ready = "ready";

    private static readonly JsonSerializerOptions ResponseOptions = new(JsonSerializerDefaults.Web);

    public static IServiceCollection AddDroneAidHealthChecks(this IServiceCollection services)
    {
        // "live" has no checks at all: it only proves the process answers. Readiness adds the database.
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: [Ready]);
        return services;
    }

    /// <summary>
    /// <c>/health/live</c>: the process is up (never depends on the database, so a database outage does not
    /// make an orchestrator restart a healthy API). <c>/health/ready</c> and <c>/health</c>: also needs the database.
    /// </summary>
    public static IEndpointRouteBuilder MapDroneAidHealth(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = (context, report) => Write(context, report, includeChecks: false)
        }).AllowAnonymous(); // monitors and the Docker healthcheck have no account

        var ready = new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(Ready),
            ResponseWriter = (context, report) => Write(context, report, includeChecks: true)
        };
        endpoints.MapHealthChecks("/health/ready", ready).AllowAnonymous();
        endpoints.MapHealthChecks("/health", ready).AllowAnonymous(); // kept for the Docker healthcheck and older monitors
        return endpoints;
    }

    private static Task Write(HttpContext context, HealthReport report, bool includeChecks)
    {
        context.Response.ContentType = "application/json";
        var status = report.Status == HealthStatus.Healthy ? "healthy" : "unhealthy";
        object body = includeChecks
            ? new
            {
                status,
                checks = report.Entries.ToDictionary(
                    entry => entry.Key,
                    entry => entry.Value.Status == HealthStatus.Healthy ? "healthy" : "unhealthy")
            }
            : new { status };
        return context.Response.WriteAsync(JsonSerializer.Serialize(body, ResponseOptions));
    }
}
