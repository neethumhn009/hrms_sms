using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRMS.Entity.Migrations
{
    /// <inheritdoc />
    public partial class migration_039 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AutoClockOut",
                schema: "HRMS",
                table: "AttendanceRules");

            migrationBuilder.DropColumn(
                name: "AutoDeductionDate",
                schema: "HRMS",
                table: "AttendanceRules");

            migrationBuilder.DropColumn(
                name: "EnableAutoDeduction",
                schema: "HRMS",
                table: "AttendanceRules");

            migrationBuilder.DropColumn(
                name: "EnableCompOff",
                schema: "HRMS",
                table: "AttendanceRules");

            migrationBuilder.DropColumn(
                name: "EnablePenaltyRules",
                schema: "HRMS",
                table: "AttendanceRules");

            migrationBuilder.DropColumn(
                name: "MaximumTotalBreakDuration",
                schema: "HRMS",
                table: "AttendanceRules");

            migrationBuilder.AddColumn<decimal>(
                name: "AbsentDeductionPerAbsent",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "decimal(5,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AnomalyDeductionPerAnomaly",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "decimal(5,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AbsentDeductionPerAbsent",
                schema: "HRMS",
                table: "AttendanceRules");

            migrationBuilder.DropColumn(
                name: "AnomalyDeductionPerAnomaly",
                schema: "HRMS",
                table: "AttendanceRules");

            migrationBuilder.AddColumn<bool>(
                name: "AutoClockOut",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "AutoDeductionDate",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EnableAutoDeduction",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EnableCompOff",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EnablePenaltyRules",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "MaximumTotalBreakDuration",
                schema: "HRMS",
                table: "AttendanceRules",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }
    }
}
