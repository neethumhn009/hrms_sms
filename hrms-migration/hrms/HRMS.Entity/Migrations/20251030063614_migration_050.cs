using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRMS.Entity.Migrations
{
    /// <inheritdoc />
    public partial class migration_050 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WorkLocationId",
                schema: "HRMS",
                table: "PayRegisters");

            migrationBuilder.AddColumn<bool>(
                name: "IsAdd",
                table: "SalaryRevisionItems",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeduct",
                table: "SalaryRevisionItems",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateOfJoining",
                schema: "HRMS",
                table: "PayRegisters",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Gender",
                schema: "HRMS",
                table: "PayRegisters",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAdd",
                schema: "HRMS",
                table: "PayRegisterItems",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeduct",
                schema: "HRMS",
                table: "PayRegisterItems",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsAdd",
                table: "SalaryRevisionItems");

            migrationBuilder.DropColumn(
                name: "IsDeduct",
                table: "SalaryRevisionItems");

            migrationBuilder.DropColumn(
                name: "DateOfJoining",
                schema: "HRMS",
                table: "PayRegisters");

            migrationBuilder.DropColumn(
                name: "Gender",
                schema: "HRMS",
                table: "PayRegisters");

            migrationBuilder.DropColumn(
                name: "IsAdd",
                schema: "HRMS",
                table: "PayRegisterItems");

            migrationBuilder.DropColumn(
                name: "IsDeduct",
                schema: "HRMS",
                table: "PayRegisterItems");

            migrationBuilder.AddColumn<int>(
                name: "WorkLocationId",
                schema: "HRMS",
                table: "PayRegisters",
                type: "int",
                nullable: true);
        }
    }
}
