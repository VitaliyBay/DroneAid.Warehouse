using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace DroneAid.Barcelona.Api.Data;

/// <summary>
/// Before versioned migrations, tables were created by <c>EnsureCreated</c> plus three hand-written SQL migrations.
/// A database from that time already has every table, so running the baseline migration would fail with
/// "relation already exists". This records the baseline as applied instead, and leaves the data alone.
/// Databases created by migrations (everything new) never take this path. It can be deleted once no pre-migration
/// database is left. A pre-migration database that is missing a table is refused with a clear error instead of being
/// adopted half-way.
/// </summary>
public static class LegacyDatabaseAdopter
{
    private const string LastLegacyMigration = "202612160001_ReworkDroneStatuses";

    private const long AdvisoryLockKey = 727_001_217;

    private static readonly string[] ExpectedTables =
    [
        "users", "component_types", "component_stock", "component_requests", "drone_requests",
        "drones", "drone_components", "drone_issues", "drone_videos", "inventory_audit_events"
    ];

    private static readonly string[] LegacyMigrations =
    [
        "202611020001_AddDroneRequests",
        "202611090001_AddDroneRegistry",
        LastLegacyMigration
    ];

    /// <returns>True when a database from before versioned migrations was found and adopted.</returns>
    public static async Task<bool> AdoptAsync(DroneAidDbContext database, CancellationToken cancellationToken = default)
    {
        var baseline = database.Database.GetMigrations().First();
        var connection = database.Database.GetDbConnection();
        var closeAfterwards = connection.State != ConnectionState.Open;
        if (closeAfterwards)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            if (!await TableExistsAsync(connection, "users", cancellationToken))
            {
                return false; // An empty database: the baseline migration creates everything.
            }

            var missing = new List<string>();
            foreach (var table in ExpectedTables)
            {
                if (!await TableExistsAsync(connection, table, cancellationToken))
                {
                    missing.Add(table);
                }
            }

            if (missing.Count > 0)
            {
                throw new InvalidOperationException(
                    $"The database predates versioned migrations and is missing tables ({string.Join(", ", missing)}), so it cannot be adopted automatically. Restore a backup or create the missing tables by hand.");
            }

            if (await TableExistsAsync(connection, "__EFMigrationsHistory", cancellationToken)
                && await HistoryContainsAsync(connection, baseline, cancellationToken))
            {
                return false;
            }

            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            // Two API instances starting together: the second waits here, then sees the baseline already recorded.
            await ExecuteAsync(connection, transaction, $"SELECT pg_advisory_xact_lock({AdvisoryLockKey})", cancellationToken);
            await ExecuteAsync(
                connection,
                transaction,
                """
                CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
                    "MigrationId" character varying(150) NOT NULL PRIMARY KEY,
                    "ProductVersion" character varying(32) NOT NULL
                )
                """,
                cancellationToken);

            if (await HistoryContainsAsync(connection, baseline, cancellationToken, transaction))
            {
                return false;
            }

            if (!await HistoryContainsAsync(connection, LastLegacyMigration, cancellationToken, transaction))
            {
                // The status rework had not run yet: do what that migration did.
                await ExecuteAsync(
                    connection,
                    transaction,
                    """
                    UPDATE drones SET "Status" = 'Assembled' WHERE "Status" = 'Available';
                    UPDATE drones SET "Status" = 'NeedsRepair' WHERE "Status" = 'Unavailable'
                    """,
                    cancellationToken);
            }

            foreach (var legacy in LegacyMigrations)
            {
                await ExecuteAsync(
                    connection,
                    transaction,
                    $"""DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" = '{legacy}'""",
                    cancellationToken);
            }

            var productVersion = database.Model.FindAnnotation("ProductVersion")?.Value as string ?? "10.0.4";
            await ExecuteAsync(
                connection,
                transaction,
                $"""INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES ('{baseline}', '{productVersion}')""",
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        finally
        {
            if (closeAfterwards)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task<bool> TableExistsAsync(DbConnection connection, string table, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT to_regclass('public.\"{table}\"') IS NOT NULL";
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task<bool> HistoryContainsAsync(
        DbConnection connection,
        string migrationId,
        CancellationToken cancellationToken,
        DbTransaction? transaction = null)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""SELECT EXISTS (SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '{migrationId}')""";
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task ExecuteAsync(
        DbConnection connection,
        DbTransaction transaction,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
