using DroneAid.Barcelona.Api.Contracts.Drones;
using DroneAid.Barcelona.Api.Controllers;
using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace DroneAid.Barcelona.Api.Tests;

/// <summary>Two requests can both pass the "code is free" check; the unique index in the database then decides.</summary>
public sealed class DronesControllerConflictTests
{
    private static (DroneAidDbContext Database, UniqueViolationInterceptor Interceptor) CreateDatabase()
    {
        var interceptor = new UniqueViolationInterceptor();
        var options = new DbContextOptionsBuilder<DroneAidDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(interceptor)
            .Options;
        return (new DroneAidDbContext(options), interceptor);
    }

    private static string ErrorCode(IActionResult result)
    {
        var body = Assert.IsType<ConflictObjectResult>(result).Value!;
        return (string)body.GetType().GetProperty("code")!.GetValue(body)!;
    }

    [Fact]
    public async Task Create_answers_409_when_the_database_refuses_a_duplicate_code()
    {
        var (database, interceptor) = CreateDatabase();
        var controller = new DronesController(database, NullLogger<DronesController>.Instance);
        interceptor.Armed = true;

        var result = await controller.Create(
            new CreateDroneRequest("DABCN0001", "Falcon", DroneType.Digital, null, null),
            CancellationToken.None);

        Assert.Equal("drone.code.duplicate", ErrorCode(result.Result!));
    }

    [Fact]
    public async Task Update_answers_409_when_the_database_refuses_a_duplicate_code()
    {
        var (database, interceptor) = CreateDatabase();
        var controller = new DronesController(database, NullLogger<DronesController>.Instance);
        var created = (CreatedAtActionResult)(await controller.Create(
            new CreateDroneRequest("DABCN0001", "Falcon", DroneType.Digital, null, null),
            CancellationToken.None)).Result!;
        var id = ((DroneDetailResponse)created.Value!).Id;
        interceptor.Armed = true;

        var result = await controller.Update(
            id,
            new UpdateDroneRequest("DABCN0002", "Falcon", DroneType.Digital, DroneStatus.ToOrder),
            CancellationToken.None);

        Assert.Equal("drone.code.duplicate", ErrorCode(result.Result!));
    }
}
