using DroneAid.Barcelona.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DroneAid.Barcelona.Api.IntegrationTests.Postgres;

/// <summary>Runs the real migrations and the startup seeding against PostgreSQL (the in-memory tests skip all of this).</summary>
public sealed class PostgresMigrationTests
{
    private static readonly string[] ExpectedTables =
    [
        "users", "component_types", "component_stock", "component_requests", "drone_requests",
        "drones", "drone_components", "drone_issues", "drone_videos", "inventory_audit_events"
    ];

    private const string LegacyHistory =
        """
        DELETE FROM "__EFMigrationsHistory";
        INSERT INTO "__EFMigrationsHistory" VALUES
          ('202611020001_AddDroneRequests', '9.0.1'),
          ('202611090001_AddDroneRegistry', '9.0.1'),
          ('202612160001_ReworkDroneStatuses', '10.0.4')
        """;

    private static async Task StartUpAsync(TestDatabase database)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Admin:UserName"] = TestAuth.AdminUserName,
                ["Admin:Password"] = TestAuth.AdminPassword
            })
            .Build());
        services.AddDbContext<DroneAidDbContext>(options => options.UseNpgsql(database.ConnectionString));
        await using var provider = services.BuildServiceProvider();
        await DatabaseInitializer.InitialiseAsync(provider);
    }

    /// <summary>
    /// A database as the versions before versioned migrations left it: the tables of the first migration (the
    /// schema the old code created), the old history rows, and none of the later migrations.
    /// </summary>
    private static async Task<TestDatabase> CreateLegacyDatabaseAsync()
    {
        var database = await TestDatabase.CreateAsync();
        await using (var context = database.CreateContext())
        {
            var baseline = context.Database.GetMigrations().First();
            await context.GetService<IMigrator>().MigrateAsync(baseline);
        }

        await database.ExecuteAsync(LegacyHistory);
        return database;
    }

    /// <summary>The number of migrations in the code: what a fully migrated database has in its history.</summary>
    private static int AllMigrations
    {
        get
        {
            using var context = new DroneAidDbContext(new DbContextOptionsBuilder<DroneAidDbContext>().UseNpgsql("Host=not-used").Options);
            return context.Database.GetMigrations().Count();
        }
    }

    private static Task InsertDroneAsync(TestDatabase database, string code, string status) =>
        database.ExecuteAsync(
            $"""
            INSERT INTO drones ("Id", "Code", "NormalizedCode", "Nickname", "Type", "Status", "StatusChangedAtUtc", "CreatedAtUtc", "UpdatedAtUtc")
            VALUES (gen_random_uuid(), '{code}', '{code}', 'Legacy {code}', 'Digital', '{status}', now(), now(), now())
            """);

    private static Task<long> HistoryCountAsync(TestDatabase database) =>
        database.ScalarAsync<long>("""SELECT count(*) FROM "__EFMigrationsHistory" """);

    [PostgresFact]
    public async Task A_new_database_is_built_from_the_migrations_and_seeded()
    {
        await using var database = await TestDatabase.CreateAsync();

        await StartUpAsync(database);

        await using var context = database.CreateContext();
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.Equal(context.Database.GetMigrations().ToList(), (await context.Database.GetAppliedMigrationsAsync()).ToList());
        foreach (var table in ExpectedTables)
        {
            Assert.True(
                await database.ScalarAsync<bool>($"SELECT to_regclass('public.\"{table}\"') IS NOT NULL"),
                $"Table {table} is missing");
        }

        Assert.True(await context.Users.AnyAsync(user => user.NormalizedUserName == "TEST-ADMIN" && user.IsActive));
        Assert.False(await context.Users.AnyAsync(user => user.NormalizedUserName == "DAB_TEST"));
        Assert.True(await context.ComponentTypes.AnyAsync());
    }

    [PostgresFact]
    public async Task A_database_that_has_the_old_development_account_keeps_it_but_switches_it_off()
    {
        await using var database = await CreateLegacyDatabaseAsync();
        await database.ExecuteAsync(
            """
            INSERT INTO users ("Id", "UserName", "NormalizedUserName", "PasswordHash", "PasswordSalt", "Role", "CreatedAtUtc")
            VALUES (gen_random_uuid(), 'DAB_Test', 'DAB_TEST', 'x', 'y', 'Administrator', now())
            """);

        await StartUpAsync(database);

        Assert.False(await database.ScalarAsync<bool>("""SELECT "IsActive" FROM users WHERE "NormalizedUserName" = 'DAB_TEST'"""));
        Assert.True(await database.ScalarAsync<bool>("""SELECT "IsActive" FROM users WHERE "NormalizedUserName" = 'TEST-ADMIN'"""));
    }

    [PostgresFact]
    public async Task Starting_twice_changes_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await StartUpAsync(database);
        var users = await database.ScalarAsync<long>("SELECT count(*) FROM users");
        var componentTypes = await database.ScalarAsync<long>("SELECT count(*) FROM component_types");

        await StartUpAsync(database);

        Assert.Equal(AllMigrations, await HistoryCountAsync(database));
        Assert.Equal(users, await database.ScalarAsync<long>("SELECT count(*) FROM users"));
        Assert.Equal(componentTypes, await database.ScalarAsync<long>("SELECT count(*) FROM component_types"));
    }

    [PostgresFact]
    public async Task A_database_from_before_versioned_migrations_is_adopted_and_keeps_its_data()
    {
        await using var database = await CreateLegacyDatabaseAsync();
        await InsertDroneAsync(database, "LEG-1", "Assembled");
        await InsertDroneAsync(database, "LEG-2", "NeedsRepair");
        await database.ExecuteAsync(
            """
            INSERT INTO users ("Id", "UserName", "NormalizedUserName", "PasswordHash", "PasswordSalt", "Role", "CreatedAtUtc")
            VALUES (gen_random_uuid(), 'Legacy Mentor', 'LEGACY MENTOR', 'x', 'y', 'Administrator', now())
            """);
        var users = await database.ScalarAsync<long>("SELECT count(*) FROM users");

        await StartUpAsync(database);

        await using var context = database.CreateContext();
        Assert.Equal(context.Database.GetMigrations().ToList(), (await context.Database.GetAppliedMigrationsAsync()).ToList());
        Assert.Equal(AllMigrations, await HistoryCountAsync(database));
        Assert.Equal(2, await database.ScalarAsync<long>("SELECT count(*) FROM drones"));
        Assert.Equal(users + 1, await database.ScalarAsync<long>("SELECT count(*) FROM users")); // the configured administrator is new
        Assert.True(await database.ScalarAsync<bool>("""SELECT "IsActive" FROM users WHERE "NormalizedUserName" = 'LEGACY MENTOR'"""));
        // The single "Administrator" role of the first version became the super administrator; nothing else changed.
        Assert.Equal("SuperAdmin", await database.ScalarAsync<string>("""SELECT "Role" FROM users WHERE "NormalizedUserName" = 'LEGACY MENTOR'"""));
        Assert.False(await database.ScalarAsync<bool>("""SELECT "MustChangePassword" FROM users WHERE "NormalizedUserName" = 'LEGACY MENTOR'"""));
    }

    [PostgresFact]
    public async Task Adoption_renames_the_old_statuses_when_that_rework_had_not_run()
    {
        await using var database = await CreateLegacyDatabaseAsync();
        await database.ExecuteAsync("""DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" = '202612160001_ReworkDroneStatuses'""");
        await InsertDroneAsync(database, "OLD-1", "Available");
        await InsertDroneAsync(database, "OLD-2", "Unavailable");
        await InsertDroneAsync(database, "OLD-3", "InTesting");

        await StartUpAsync(database);

        Assert.Equal("Assembled", await database.ScalarAsync<string>("""SELECT "Status" FROM drones WHERE "Code" = 'OLD-1'"""));
        Assert.Equal("NeedsRepair", await database.ScalarAsync<string>("""SELECT "Status" FROM drones WHERE "Code" = 'OLD-2'"""));
        Assert.Equal("InTesting", await database.ScalarAsync<string>("""SELECT "Status" FROM drones WHERE "Code" = 'OLD-3'"""));
    }

    [PostgresFact]
    public async Task Adoption_leaves_statuses_alone_when_the_rework_had_already_run()
    {
        await using var database = await CreateLegacyDatabaseAsync();
        await InsertDroneAsync(database, "NEW-1", "Shipped");

        await StartUpAsync(database);

        Assert.Equal("Shipped", await database.ScalarAsync<string>("""SELECT "Status" FROM drones WHERE "Code" = 'NEW-1'"""));
    }

    [PostgresFact]
    public async Task A_legacy_database_with_a_missing_table_is_refused_and_not_changed()
    {
        await using var database = await CreateLegacyDatabaseAsync();
        await database.ExecuteAsync("ALTER TABLE drone_videos RENAME TO drone_videos_gone");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => StartUpAsync(database));

        Assert.Contains("drone_videos", error.Message);
        Assert.Equal(3, await HistoryCountAsync(database));
    }

    [PostgresFact]
    public async Task Two_instances_adopting_at_the_same_time_record_the_baseline_once()
    {
        await using var database = await CreateLegacyDatabaseAsync();
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();

        var results = await Task.WhenAll(
            LegacyDatabaseAdopter.AdoptAsync(first),
            LegacyDatabaseAdopter.AdoptAsync(second));

        Assert.Single(results, adopted => adopted);
        Assert.Equal(1, await HistoryCountAsync(database));
    }
}
