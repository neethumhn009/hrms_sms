using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRMS.Entity.Migrations
{
    /// <inheritdoc />
    public partial class migration_053 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AdminId",
                table: "CompOffs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AssignRuleId",
                table: "CompOffs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "CompOffs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CompensatoryLeave",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CompensatoryPoint",
                schema: "HRMS",
                table: "CompanyRules",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DutyLeave",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "LossOfPay",
                schema: "HRMS",
                table: "CompanyRules",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CreditedLeave",
                schema: "HRMS",
                table: "AssignRules",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateIndex(
                name: "IX_CompOffs_AssignRuleId",
                table: "CompOffs",
                column: "AssignRuleId");

            migrationBuilder.AddForeignKey(
                name: "FK_CompOffs_AssignRules_AssignRuleId",
                table: "CompOffs",
                column: "AssignRuleId",
                principalSchema: "HRMS",
                principalTable: "AssignRules",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CompOffs_AssignRules_AssignRuleId",
                table: "CompOffs");

            migrationBuilder.DropIndex(
                name: "IX_CompOffs_AssignRuleId",
                table: "CompOffs");

            migrationBuilder.DropColumn(
                name: "AdminId",
                table: "CompOffs");

            migrationBuilder.DropColumn(
                name: "AssignRuleId",
                table: "CompOffs");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "CompOffs");

            migrationBuilder.DropColumn(
                name: "CompensatoryLeave",
                schema: "HRMS",
                table: "CompanyRules");

            migrationBuilder.DropColumn(
                name: "CompensatoryPoint",
                schema: "HRMS",
                table: "CompanyRules");

            migrationBuilder.DropColumn(
                name: "DutyLeave",
                schema: "HRMS",
                table: "CompanyRules");

            migrationBuilder.DropColumn(
                name: "LossOfPay",
                schema: "HRMS",
                table: "CompanyRules");

            migrationBuilder.DropColumn(
                name: "CreditedLeave",
                schema: "HRMS",
                table: "AssignRules");
        }
    }
}
