using DroneAid.Barcelona.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DroneAid.Barcelona.Api.Migrations;

/// <summary>
/// Replaces the statuses Available / Unavailable with the workflow To order, Assembled, In testing,
/// Needs repair, Awaiting shipment, Shipped, Delivered. Existing drones keep their data: Available
/// becomes Assembled; Unavailable becomes Needs repair so the drone is looked at again.
/// </summary>
[DbContext(typeof(DroneAidDbContext))]
[Migration("202612160001_ReworkDroneStatuses")]
public sealed class ReworkDroneStatuses : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE drones SET "Status" = 'Assembled' WHERE "Status" = 'Available';
            UPDATE drones SET "Status" = 'NeedsRepair' WHERE "Status" = 'Unavailable';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE drones SET "Status" = 'Available' WHERE "Status" IN ('ToOrder', 'Assembled', 'AwaitingShipment');
            UPDATE drones SET "Status" = 'Unavailable' WHERE "Status" IN ('Shipped', 'Delivered');
            """);
    }
}
