using DroneAid.Barcelona.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DroneAid.Barcelona.Api.IntegrationTests.Postgres;

/// <summary>An empty, uniquely named PostgreSQL database that is dropped when the test is done.</summary>
public sealed class TestDatabase : IAsyncDisposable
{
    public const string Variable = "DRONEAID_TEST_POSTGRES";

    private readonly string adminConnectionString;
    private readonly string name;

    private TestDatabase(string adminConnectionString, string name, string connectionString)
    {
        this.adminConnectionString = adminConnectionString;
        this.name = name;
        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }

    public static async Task<TestDatabase> CreateAsync()
    {
        var admin = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrWhiteSpace(admin))
        {
            throw new InvalidOperationException(
                $"{Variable} is not set. These tests need a PostgreSQL server (see docs/testing.md).");
        }

        var name = "droneaid_test_" + Guid.NewGuid().ToString("N");
        await ExecuteAsync(admin, $"CREATE DATABASE \"{name}\"");
        var connectionString = new NpgsqlConnectionStringBuilder(admin) { Database = name, Pooling = false }.ConnectionString;
        return new TestDatabase(admin, name, connectionString);
    }

    public DroneAidDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<DroneAidDbContext>().UseNpgsql(ConnectionString).Options);

    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public Task ExecuteAsync(string sql) => ExecuteAsync(ConnectionString, sql);

    public async ValueTask DisposeAsync()
    {
        await ExecuteAsync(adminConnectionString, $"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)");
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
