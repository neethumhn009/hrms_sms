using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRMS.Entity.Migrations
{
    /// <inheritdoc />
    public partial class migration_036 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EffectiveTo",
                schema: "HRMS",
                table: "AssignSalaryStructures");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                schema: "HRMS",
                table: "WorkDetails",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "RuleName",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<Guid>(
                name: "AdminId",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "SchoolId",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "AdminId",
                schema: "HRMS",
                table: "AssignAttendanceRules",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SchoolId",
                schema: "HRMS",
                table: "AssignAttendanceRules",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AdminId",
                schema: "HRMS",
                table: "AttendanceRules");

            migrationBuilder.DropColumn(
                name: "SchoolId",
                schema: "HRMS",
                table: "AttendanceRules");

            migrationBuilder.DropColumn(
                name: "AdminId",
                schema: "HRMS",
                table: "AssignAttendanceRules");

            migrationBuilder.DropColumn(
                name: "SchoolId",
                schema: "HRMS",
                table: "AssignAttendanceRules");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                schema: "HRMS",
                table: "WorkDetails",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "RuleName",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AddColumn<DateTime>(
                name: "EffectiveTo",
                schema: "HRMS",
                table: "AssignSalaryStructures",
                type: "datetime2",
                nullable: true);
        }
    }
}
