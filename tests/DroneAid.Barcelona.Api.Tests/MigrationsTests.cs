using DroneAid.Barcelona.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DroneAid.Barcelona.Api.Tests;

public sealed class MigrationsTests
{
    [Fact]
    public void Migrations_match_the_model()
    {
        // A model change without "dotnet ef migrations add" would only fail at runtime on PostgreSQL,
        // because the integration tests use an in-memory database that never runs migrations.
        var options = new DbContextOptionsBuilder<DroneAidDbContext>()
            .UseNpgsql("Host=localhost;Database=never_opened;Username=never_opened")
            .Options;
        using var database = new DroneAidDbContext(options);

        Assert.False(
            database.Database.HasPendingModelChanges(),
            "The model has changes that no migration covers. Run: dotnet ef migrations add <Name> --project src/DroneAid.Barcelona.Api");
    }

    [Fact]
    public void Migrations_are_ordered_and_start_with_the_baseline()
    {
        var options = new DbContextOptionsBuilder<DroneAidDbContext>()
            .UseNpgsql("Host=localhost;Database=never_opened;Username=never_opened")
            .Options;
        using var database = new DroneAidDbContext(options);

        var migrations = database.Database.GetMigrations().ToList();

        Assert.NotEmpty(migrations);
        Assert.EndsWith("_InitialCreate", migrations[0]);
        Assert.Equal(migrations.OrderBy(id => id, StringComparer.Ordinal), migrations);
    }
}
