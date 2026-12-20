using DroneAid.Barcelona.Api.Contracts.Authentication;
using DroneAid.Barcelona.Api.Controllers;
using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Models;
using DroneAid.Barcelona.Api.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DroneAid.Barcelona.Api.Tests;

public sealed class AuthenticationControllerTests
{
    [Fact]
    public async Task Login_returns_the_user_when_credentials_are_valid()
    {
        await using var database = CreateDatabase();
        var credentials = PasswordHasher.CreateHash("qwerty123");
        database.Users.Add(new AppUser
        {
            UserName = "DAB_Test",
            NormalizedUserName = "DAB_TEST",
            PasswordHash = credentials.Hash,
            PasswordSalt = credentials.Salt,
            Role = "Administrator"
        });
        await database.SaveChangesAsync();
        var controller = new AuthenticationController(database, NullLogger<AuthenticationController>.Instance);

        var result = await controller.Login(
            new LoginRequest { UserName = "dab_test", Password = "qwerty123" },
            CancellationToken.None);

        var response = Assert.IsType<OkObjectResult>(result.Result);
        var user = Assert.IsType<LoginResponse>(response.Value);
        Assert.Equal("DAB_Test", user.UserName);
        Assert.Equal("Administrator", user.Role);
    }

    [Fact]
    public async Task Login_returns_unauthorized_for_an_incorrect_password()
    {
        await using var database = CreateDatabase();
        var credentials = PasswordHasher.CreateHash("qwerty123");
        database.Users.Add(new AppUser
        {
            UserName = "DAB_Test",
            NormalizedUserName = "DAB_TEST",
            PasswordHash = credentials.Hash,
            PasswordSalt = credentials.Salt,
            Role = "Administrator"
        });
        await database.SaveChangesAsync();
        var controller = new AuthenticationController(database, NullLogger<AuthenticationController>.Instance);

        var result = await controller.Login(
            new LoginRequest { UserName = "DAB_Test", Password = "wrong-password" },
            CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    [Fact]
    public async Task A_failed_sign_in_is_logged_without_the_user_name_or_password()
    {
        await using var database = CreateDatabase();
        var logger = new ListLogger<AuthenticationController>();
        var controller = new AuthenticationController(database, logger);

        await controller.Login(
            new LoginRequest { UserName = "someone.private", Password = "hunter2-secret" },
            CancellationToken.None);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.DoesNotContain("someone.private", entry.Message);
        Assert.DoesNotContain("hunter2", entry.Message);
    }

    private static DroneAidDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<DroneAidDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new DroneAidDbContext(options);
    }
}
