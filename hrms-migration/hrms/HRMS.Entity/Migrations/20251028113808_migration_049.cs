using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRMS.Entity.Migrations
{
    /// <inheritdoc />
    public partial class migration_049 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Applicability",
                schema: "HRMS",
                table: "CompanyRules");

            migrationBuilder.DropColumn(
                name: "BackdatedLeavesAllowed",
                schema: "HRMS",
                table: "CompanyRules");

            migrationBuilder.DropColumn(
                name: "BackdatedLeavesAllowedUpTo",
                schema: "HRMS",
                table: "CompanyRules");

            migrationBuilder.DropColumn(
                name: "FutureDatedLeavesAllowed",
                schema: "HRMS",
                table: "CompanyRules");

            migrationBuilder.DropColumn(
                name: "FutureDatedLeavesAllowedAfter",
                schema: "HRMS",
                table: "CompanyRules");

            migrationBuilder.DropColumn(
                name: "NegativeLeavesAllowed",
                schema: "HRMS",
                table: "CompanyRules");

            migrationBuilder.AlterColumn<bool>(
                name: "WeekendsBWLeave",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: true,
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<int>(
                name: "SchoolId",
                schema: "HRMS",
                table: "CompanyRules",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "MaxLeaveEncashable",
                schema: "HRMS",
                table: "CompanyRules",
                type: "int",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "LeaveName",
                schema: "HRMS",
                table: "CompanyRules",
                type: "nvarchar(25)",
                maxLength: 25,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(25)",
                oldMaxLength: 25,
                oldNullable: true);

            migrationBuilder.AlterColumn<bool>(
                name: "LeaveEncashEnabled",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: true,
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                schema: "HRMS",
                table: "CompanyRules",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AlterColumn<bool>(
                name: "CarryForwardEnabled",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: true,
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<int>(
                name: "ApplyLeavesForNextYearTill",
                schema: "HRMS",
                table: "CompanyRules",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40,
                oldNullable: true);

            migrationBuilder.AlterColumn<bool>(
                name: "AllowedUnderProbation",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: true,
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<bool>(
                name: "AllowedUnderNoticePeriod",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: true,
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<bool>(
                name: "AllLeaveEncashable",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: true,
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<Guid>(
                name: "AdminId",
                schema: "HRMS",
                table: "CompanyRules",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "AccrualPeriod",
                schema: "HRMS",
                table: "CompanyRules",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "AccrualFrequency",
                schema: "HRMS",
                table: "CompanyRules",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<bool>(
                name: "WeekendsBWLeave",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "SchoolId",
                schema: "HRMS",
                table: "CompanyRules",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "MaxLeaveEncashable",
                schema: "HRMS",
                table: "CompanyRules",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "LeaveName",
                schema: "HRMS",
                table: "CompanyRules",
                type: "nvarchar(25)",
                maxLength: 25,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(25)",
                oldMaxLength: 25);

            migrationBuilder.AlterColumn<bool>(
                name: "LeaveEncashEnabled",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                schema: "HRMS",
                table: "CompanyRules",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000);

            migrationBuilder.AlterColumn<bool>(
                name: "CarryForwardEnabled",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ApplyLeavesForNextYearTill",
                schema: "HRMS",
                table: "CompanyRules",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<bool>(
                name: "AllowedUnderProbation",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldNullable: true);

            migrationBuilder.AlterColumn<bool>(
                name: "AllowedUnderNoticePeriod",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldNullable: true);

            migrationBuilder.AlterColumn<bool>(
                name: "AllLeaveEncashable",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "AdminId",
                schema: "HRMS",
                table: "CompanyRules",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<string>(
                name: "AccrualPeriod",
                schema: "HRMS",
                table: "CompanyRules",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "AccrualFrequency",
                schema: "HRMS",
                table: "CompanyRules",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "Applicability",
                schema: "HRMS",
                table: "CompanyRules",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "BackdatedLeavesAllowed",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "BackdatedLeavesAllowedUpTo",
                schema: "HRMS",
                table: "CompanyRules",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "FutureDatedLeavesAllowed",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "FutureDatedLeavesAllowedAfter",
                schema: "HRMS",
                table: "CompanyRules",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NegativeLeavesAllowed",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }
    }
}
