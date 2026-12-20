using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Models;
using DroneAid.Barcelona.Api.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DroneAid.Barcelona.Api.Tests;

public sealed class AdministratorSeederTests
{
    private static DroneAidDbContext CreateDatabase() =>
        new(new DbContextOptionsBuilder<DroneAidDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static IConfiguration Settings(string? userName, string? password) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Admin:UserName"] = userName, ["Admin:Password"] = password })
            .Build();

    private static AppUser Account(string name, bool active = true)
    {
        var hash = PasswordHasher.CreateHash("old-password-123");
        return new AppUser
        {
            UserName = name,
            NormalizedUserName = name.ToUpperInvariant(),
            PasswordHash = hash.Hash,
            PasswordSalt = hash.Salt,
            Role = "Administrator",
            IsActive = active
        };
    }

    [Fact]
    public async Task Creates_the_configured_administrator_with_a_hashed_password()
    {
        await using var database = CreateDatabase();

        await AdministratorSeeder.EnsureAsync(database, Settings("Vitaliy", "a-long-secret-pass"), NullLogger.Instance);

        var user = await database.Users.SingleAsync();
        Assert.Equal("Vitaliy", user.UserName);
        Assert.Equal("Administrator", user.Role);
        Assert.True(user.IsActive);
        Assert.DoesNotContain("a-long-secret-pass", user.PasswordHash, StringComparison.Ordinal);
        Assert.True(PasswordHasher.Verify("a-long-secret-pass", user.PasswordHash, user.PasswordSalt));
    }

    [Fact]
    public async Task Does_not_change_an_existing_account_when_the_configured_password_changes()
    {
        await using var database = CreateDatabase();
        await AdministratorSeeder.EnsureAsync(database, Settings("Vitaliy", "first-long-password"), NullLogger.Instance);

        await AdministratorSeeder.EnsureAsync(database, Settings("vitaliy", "second-long-password"), NullLogger.Instance);

        var user = await database.Users.SingleAsync();
        Assert.True(PasswordHasher.Verify("first-long-password", user.PasswordHash, user.PasswordSalt));
    }

    [Theory]
    [InlineData("ab", "a-long-secret-pass")]
    [InlineData("Vitaliy", "short")]
    [InlineData("Vitaliy", "")]
    [InlineData("", "a-long-secret-pass")]
    [InlineData("DAB_Test", "a-long-secret-pass")]
    [InlineData("Vitaliy", "replace-with-a-long-local-password")]
    [InlineData("Vitaliy", "change-me-long-random-admin-password")]
    public async Task Refuses_to_start_with_a_weak_or_retired_administrator_setting(string userName, string password)
    {
        await using var database = CreateDatabase();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            AdministratorSeeder.EnsureAsync(database, Settings(userName, password), NullLogger.Instance));
    }

    [Fact]
    public async Task Deactivates_the_retired_development_account_and_never_creates_it_again()
    {
        await using var database = CreateDatabase();
        database.Users.Add(Account("DAB_Test"));
        await database.SaveChangesAsync();

        await AdministratorSeeder.EnsureAsync(database, Settings(null, null), NullLogger.Instance);

        Assert.False((await database.Users.SingleAsync()).IsActive);
    }

    [Fact]
    public async Task Without_any_setting_it_creates_nothing_and_warns_when_nobody_can_sign_in()
    {
        await using var database = CreateDatabase();
        var logger = new ListLogger<AdministratorSeederTests>();

        await AdministratorSeeder.EnsureAsync(database, Settings(null, null), logger);

        Assert.Empty(database.Users);
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("nobody can sign in", StringComparison.Ordinal));
    }
}
