namespace DroneAid.Barcelona.Api.IntegrationTests.Postgres;

/// <summary>
/// A test that needs a real PostgreSQL server (set <c>DRONEAID_TEST_POSTGRES</c> to an administrator connection string,
/// for example <c>Host=localhost;Username=postgres;Password=...</c>). It is skipped on a machine without one, but never
/// in CI (the <c>CI</c> variable is set there), where a missing server must fail the build, not hide the tests.
/// </summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        var configured = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(TestDatabase.Variable));
        var inCi = string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);
        if (!configured && !inCi)
        {
            Skip = $"No PostgreSQL for tests: set {TestDatabase.Variable} (see docs/testing.md).";
        }
    }
}
