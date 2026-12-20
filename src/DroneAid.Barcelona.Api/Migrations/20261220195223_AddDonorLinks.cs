using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DroneAid.Barcelona.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddDonorLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "donor_links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DroneId = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PasscodeHash = table.Column<string>(type: "text", nullable: false),
                    PasscodeSalt = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FailedPasscodeCount = table.Column<int>(type: "integer", nullable: false),
                    BlockedUntilUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ConcurrencyStamp = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_donor_links", x => x.Id);
                    table.ForeignKey(
                        name: "FK_donor_links_drones_DroneId",
                        column: x => x.DroneId,
                        principalTable: "drones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "donor_sessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DonorLinkId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_donor_sessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_donor_sessions_donor_links_DonorLinkId",
                        column: x => x.DonorLinkId,
                        principalTable: "donor_links",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_donor_links_DroneId",
                table: "donor_links",
                column: "DroneId");

            migrationBuilder.CreateIndex(
                name: "IX_donor_links_TokenHash",
                table: "donor_links",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_donor_sessions_DonorLinkId",
                table: "donor_sessions",
                column: "DonorLinkId");

            migrationBuilder.CreateIndex(
                name: "IX_donor_sessions_TokenHash",
                table: "donor_sessions",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "donor_sessions");

            migrationBuilder.DropTable(
                name: "donor_links");
        }
    }
}
