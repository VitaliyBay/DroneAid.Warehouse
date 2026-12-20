using DroneAid.Barcelona.Api.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DroneAid.Barcelona.Api.Infrastructure;

/// <summary>Healthy when the app can open a connection to the database.</summary>
public sealed class DatabaseHealthCheck(DroneAidDbContext database, ILogger<DatabaseHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await database.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("The database does not answer.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Log the cause; the health response itself stays free of connection details.
            logger.LogError(exception, "The database health check failed");
            return HealthCheckResult.Unhealthy("The database check failed.");
        }
    }
}
