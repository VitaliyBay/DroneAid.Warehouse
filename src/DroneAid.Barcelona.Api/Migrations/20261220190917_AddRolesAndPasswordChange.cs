using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DroneAid.Barcelona.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddRolesAndPasswordChange : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "ExtraPermissions",
                table: "users",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<bool>(
                name: "MustChangePassword",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValueSql: "false");

            migrationBuilder.AddColumn<List<string>>(
                name: "RemovedPermissions",
                table: "users",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<Guid>(
                name: "ActorUserId",
                table: "auth_audit_events",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Detail",
                table: "auth_audit_events",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            // The single "Administrator" role of the first version is now the super administrator.
            migrationBuilder.Sql("""UPDATE users SET "Role" = 'SuperAdmin' WHERE "Role" = 'Administrator'""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""UPDATE users SET "Role" = 'Administrator' WHERE "Role" = 'SuperAdmin'""");

            migrationBuilder.DropColumn(
                name: "ExtraPermissions",
                table: "users");

            migrationBuilder.DropColumn(
                name: "MustChangePassword",
                table: "users");

            migrationBuilder.DropColumn(
                name: "RemovedPermissions",
                table: "users");

            migrationBuilder.DropColumn(
                name: "ActorUserId",
                table: "auth_audit_events");

            migrationBuilder.DropColumn(
                name: "Detail",
                table: "auth_audit_events");
        }
    }
}
