using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRMS.Entity.Migrations
{
    /// <inheritdoc />
    public partial class migration_060 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ResignationLetterFileExtension",
                schema: "HRMS",
                table: "ResignationForm",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResignationLetterFileName",
                schema: "HRMS",
                table: "ResignationForm",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResignationLetterFilePath",
                schema: "HRMS",
                table: "ResignationForm",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ResignationLetterFileSize",
                schema: "HRMS",
                table: "ResignationForm",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResignationLetterUploadDate",
                schema: "HRMS",
                table: "ResignationForm",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ResignationLetterFileExtension",
                schema: "HRMS",
                table: "ResignationForm");

            migrationBuilder.DropColumn(
                name: "ResignationLetterFileName",
                schema: "HRMS",
                table: "ResignationForm");

            migrationBuilder.DropColumn(
                name: "ResignationLetterFilePath",
                schema: "HRMS",
                table: "ResignationForm");

            migrationBuilder.DropColumn(
                name: "ResignationLetterFileSize",
                schema: "HRMS",
                table: "ResignationForm");

            migrationBuilder.DropColumn(
                name: "ResignationLetterUploadDate",
                schema: "HRMS",
                table: "ResignationForm");
        }
    }
}
