using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DroneAid.Barcelona.Api.Security;

/// <summary>
/// Creates the first administrator from configuration (<c>Admin:UserName</c> and <c>Admin:Password</c>, set from the
/// environment, never from git) and switches off the old development account. The password is only used while the
/// account does not exist: changing it in configuration later does not change an existing account.
/// </summary>
public static class AdministratorSeeder
{
    public const string AdministratorRole = "Administrator";
    public const int MinimumPasswordLength = 12;

    /// <summary>The development account of earlier versions. It must never sign in again.</summary>
    private const string RetiredUserName = "DAB_TEST";

    public static async Task EnsureAsync(DroneAidDbContext database, IConfiguration configuration, ILogger logger)
    {
        foreach (var retired in await database.Users
                     .Where(user => user.NormalizedUserName == RetiredUserName && user.IsActive)
                     .ToListAsync())
        {
            retired.IsActive = false;
            logger.LogWarning("The retired development account was deactivated");
        }

        var userName = configuration["Admin:UserName"]?.Trim();
        var password = configuration["Admin:Password"];
        if (string.IsNullOrEmpty(userName) && string.IsNullOrEmpty(password))
        {
            await database.SaveChangesAsync();
            if (!await database.Users.AnyAsync(user => user.IsActive && user.Role == AdministratorRole))
            {
                logger.LogWarning(
                    "There is no active administrator and none is configured: nobody can sign in. Set Admin__UserName and Admin__Password.");
            }

            return;
        }

        if (string.IsNullOrEmpty(userName) || userName.Length is < 3 or > 100)
        {
            throw new InvalidOperationException("Admin:UserName must be 3 to 100 characters.");
        }

        if (string.IsNullOrEmpty(password) || password.Length < MinimumPasswordLength)
        {
            throw new InvalidOperationException($"Admin:Password must be at least {MinimumPasswordLength} characters.");
        }

        if (password.StartsWith("replace-with", StringComparison.OrdinalIgnoreCase)
            || password.StartsWith("change-me", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Admin:Password is still the placeholder from the example file; choose your own.");
        }

        var normalized = userName.ToUpperInvariant();
        if (normalized == RetiredUserName)
        {
            throw new InvalidOperationException("Admin:UserName cannot be the retired development account name.");
        }

        if (!await database.Users.AnyAsync(user => user.NormalizedUserName == normalized))
        {
            var hash = PasswordHasher.CreateHash(password);
            database.Users.Add(new AppUser
            {
                UserName = userName,
                NormalizedUserName = normalized,
                PasswordHash = hash.Hash,
                PasswordSalt = hash.Salt,
                Role = AdministratorRole
            });
            logger.LogInformation("The configured administrator account was created");
        }

        await database.SaveChangesAsync();
    }
}
