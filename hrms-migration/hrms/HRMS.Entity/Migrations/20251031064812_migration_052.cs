using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRMS.Entity.Migrations
{
    /// <inheritdoc />
    public partial class migration_052 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedByManagerId",
                schema: "HRMS",
                table: "StaffLeaves",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApprovedByManagerId",
                schema: "HRMS",
                table: "StaffLeaves");
        }
    }
}
