using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRMS.Entity.Migrations
{
    /// <inheritdoc />
    public partial class migration_11 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "HRMS");

            migrationBuilder.CreateTable(
                name: "AdhocDeductions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    ComponentName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdhocDeductions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AdhocEarnings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    ComponentName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdhocEarnings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AssignRuleCompanyRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AssignRuleId = table.Column<int>(type: "int", nullable: false),
                    CompanyRulesId = table.Column<int>(type: "int", nullable: false),
                    LeaveBalance = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssignRuleCompanyRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceRules",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RuleName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    InTime = table.Column<TimeSpan>(type: "time", nullable: true),
                    OutTime = table.Column<TimeSpan>(type: "time", nullable: true),
                    EnableAutoDeduction = table.Column<bool>(type: "bit", nullable: false),
                    AutoDeductionDate = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EnableAnomalyTracking = table.Column<bool>(type: "bit", nullable: false),
                    InGracePeriod = table.Column<TimeSpan>(type: "time", nullable: true),
                    OutGracePeriod = table.Column<TimeSpan>(type: "time", nullable: true),
                    FullHours = table.Column<int>(type: "int", nullable: true),
                    FullMinutes = table.Column<int>(type: "int", nullable: true),
                    HalfHours = table.Column<int>(type: "int", nullable: true),
                    HalfMinutes = table.Column<int>(type: "int", nullable: true),
                    MaximumTotalBreakDuration = table.Column<bool>(type: "bit", nullable: false),
                    AutoClockOut = table.Column<bool>(type: "bit", nullable: false),
                    EnableOverTime = table.Column<bool>(type: "bit", nullable: false),
                    EnableCompOff = table.Column<bool>(type: "bit", nullable: false),
                    EnablePenaltyRules = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BankAccounts",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AccountHolderName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    BranchName = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IfscCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    City = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    EsiNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PfNumber = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankAccounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Certifications",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CertificationTitle = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    VerifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VerifiedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    VerifiedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FilePath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Certifications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CompanyBranchLocations",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Lat = table.Column<double>(type: "float", nullable: true),
                    Lon = table.Column<double>(type: "float", nullable: true),
                    Radius = table.Column<double>(type: "float", nullable: true),
                    Active = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyBranchLocations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CompanyPolicies",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminId = table.Column<int>(type: "int", nullable: true),
                    CompanyPolicies = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PolicyDoc = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyPolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CompanyProfiles",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminId = table.Column<int>(type: "int", nullable: true),
                    RegisteredCompanyName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    BrandName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Website = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Domain = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Fb = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Twitter = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Linkedin = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Logo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InverseLogo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TypeOfCompany = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyProfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CompanyRules",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LeaveName = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Days = table.Column<int>(type: "int", nullable: true),
                    Applicability = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CreditableAccrual = table.Column<bool>(type: "bit", nullable: false),
                    AllowedUnderProbation = table.Column<bool>(type: "bit", nullable: false),
                    AllowedUnderNoticePeriod = table.Column<bool>(type: "bit", nullable: false),
                    CarryForwardEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LeaveEncashEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AllLeaveEncashable = table.Column<bool>(type: "bit", nullable: false),
                    WeekendsBWLeave = table.Column<bool>(type: "bit", nullable: false),
                    HolidaysBWLeave = table.Column<bool>(type: "bit", nullable: true),
                    AccrualFrequency = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AccrualPeriod = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MaxLeaveEncashable = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MaximumLeavesAllowedInMonth = table.Column<int>(type: "int", nullable: true),
                    ContinuousLeavesAllowed = table.Column<int>(type: "int", nullable: true),
                    NegativeLeavesAllowed = table.Column<bool>(type: "bit", nullable: false),
                    FutureDatedLeavesAllowed = table.Column<bool>(type: "bit", nullable: false),
                    BackdatedLeavesAllowed = table.Column<bool>(type: "bit", nullable: false),
                    FutureDatedLeavesAllowedAfter = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BackdatedLeavesAllowedUpTo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ApplyLeavesForNextYearTill = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    SchoolId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EducationalQualifications",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Qualification = table.Column<int>(type: "int", maxLength: 100, nullable: false),
                    Specialization = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Institution = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CompletionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Percentage = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EducationalQualifications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeGeoFences",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HomeLat = table.Column<double>(type: "float", nullable: true),
                    HomeLon = table.Column<double>(type: "float", nullable: true),
                    HomeRadius = table.Column<double>(type: "float", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeGeoFences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExperienceCertificates",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResignationId = table.Column<int>(type: "int", nullable: false),
                    CertificateFilePath = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IssuedDate = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperienceCertificates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FamilyMembers",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Relationship = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DateOfBirth = table.Column<DateOnly>(type: "date", nullable: true),
                    IsDependent = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FamilyMembers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IdProofs",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DocumentNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    UseAsDateOfBirthProof = table.Column<bool>(type: "bit", nullable: false),
                    UseAsCurrentAddressProof = table.Column<bool>(type: "bit", nullable: false),
                    UseAsPermanentAddressProof = table.Column<bool>(type: "bit", nullable: false),
                    UseAsPhotoId = table.Column<bool>(type: "bit", nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    VerifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VerifiedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    VerifiedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FilePath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdProofs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LeaveBalance",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EmployeeName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FirstName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MiddleName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    LastName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Department = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    OptionalHoliday = table.Column<float>(type: "real", nullable: true),
                    MaternityLeave = table.Column<float>(type: "real", nullable: true),
                    CasualLeave = table.Column<float>(type: "real", nullable: true),
                    LossOfPay = table.Column<float>(type: "real", nullable: true),
                    CompOff = table.Column<float>(type: "real", nullable: true),
                    LeaveType = table.Column<int>(type: "int", maxLength: 100, nullable: false),
                    Assigned = table.Column<float>(type: "real", nullable: false),
                    Used = table.Column<float>(type: "real", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeaveBalance", x => x.UserId);
                });

            migrationBuilder.CreateTable(
                name: "MyProfiles",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BloodGroup = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Marital = table.Column<int>(type: "int", maxLength: 40, nullable: true),
                    Image = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OffEmail = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AltPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    PerAddress = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    HouseType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CrntResidenceDate = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CrntCityDate = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MyProfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PayRegisters",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    FirstName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    MiddleName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    LastName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    WorkLocationId = table.Column<int>(type: "int", nullable: true),
                    Department = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Designation = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    PanNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    BankAccountHolderName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BankAccountNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    BankName = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    BranchName = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IfscCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    ESINo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PFNo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NoOfDaysInMonth = table.Column<int>(type: "int", nullable: false),
                    NoOfWorkingDays = table.Column<int>(type: "int", nullable: false),
                    WfoCount = table.Column<int>(type: "int", nullable: false),
                    LopDays = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NetSalary = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AdhocEarnings = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AdhocDeductions = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NetPay = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PayrollStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PayoutStatus = table.Column<int>(type: "int", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayRegisters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PayrollAttendances",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    AbsentDays = table.Column<int>(type: "int", nullable: false),
                    LopDays = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    WfoCount = table.Column<int>(type: "int", nullable: false),
                    OutstandingAnomalies = table.Column<int>(type: "int", nullable: false),
                    AbsentDates = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollAttendances", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Punchs",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FirstClockInTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FirstClockOutTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SecondClockInTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SecondClockOutTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsFirstClockedIn = table.Column<bool>(type: "bit", nullable: false),
                    IsFirstClockedOut = table.Column<bool>(type: "bit", nullable: false),
                    IsSecondClockedIn = table.Column<bool>(type: "bit", nullable: false),
                    IsSecondClockedOut = table.Column<bool>(type: "bit", nullable: false),
                    BreakDuration = table.Column<TimeSpan>(type: "time", nullable: true),
                    WorkDuration = table.Column<TimeSpan>(type: "time", nullable: true),
                    Overtime = table.Column<TimeSpan>(type: "time", nullable: true),
                    PunchInCount = table.Column<int>(type: "int", nullable: false),
                    PunchOutCount = table.Column<int>(type: "int", nullable: false),
                    IsShiftOne = table.Column<bool>(type: "bit", nullable: false),
                    IsShiftTwo = table.Column<bool>(type: "bit", nullable: false),
                    LastPunchType = table.Column<int>(type: "int", nullable: false),
                    IpAddress = table.Column<string>(type: "varchar(45)", nullable: false),
                    Location = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BreakCount = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: true),
                    InTimeAnomaly = table.Column<bool>(type: "bit", nullable: false),
                    OutTimeAnomaly = table.Column<bool>(type: "bit", nullable: false),
                    WorkDurationAnomaly = table.Column<bool>(type: "bit", nullable: false),
                    IsWeekWork = table.Column<bool>(type: "bit", nullable: false),
                    IsHolidayWork = table.Column<bool>(type: "bit", nullable: false),
                    IsRequested = table.Column<bool>(type: "bit", nullable: false),
                    IsApplied = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsApproved = table.Column<bool>(type: "bit", nullable: false),
                    IsRejected = table.Column<bool>(type: "bit", nullable: false),
                    IsPenaltyReverted = table.Column<bool>(type: "bit", nullable: false),
                    IsCompoffReverted = table.Column<bool>(type: "bit", nullable: false),
                    IsPenalty = table.Column<bool>(type: "bit", nullable: false),
                    WfhOrWfo = table.Column<int>(type: "int", nullable: false),
                    Outstanding = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Punchs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Reimbursements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Component = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DeclaredAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DocumentPath = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    Comment = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ApprovedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RejectedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reimbursements", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ResignationForm",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResignationDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ActualLastWorkingDay = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastWorkingDay = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NoticePeriod = table.Column<int>(type: "int", nullable: true),
                    Shortfall = table.Column<int>(type: "int", nullable: true),
                    ResignationLetter = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CancelRequested = table.Column<bool>(type: "bit", nullable: false),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdateMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AllowEdit = table.Column<bool>(type: "bit", nullable: false),
                    SchoolId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResignationForm", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Runpayroll_lop",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LopDateYear = table.Column<int>(type: "int", nullable: false),
                    LopDateMonth = table.Column<int>(type: "int", nullable: false),
                    LopCount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Runpayroll_lop", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SalaryComponents",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    ComponentName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ParentComponentNameId = table.Column<int>(type: "int", nullable: true),
                    Percent = table.Column<float>(type: "real", nullable: true),
                    IsAdd = table.Column<bool>(type: "bit", nullable: false),
                    IsDeduct = table.Column<bool>(type: "bit", nullable: false),
                    IsNet = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalaryComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalaryComponents_SalaryComponents_ParentComponentNameId",
                        column: x => x.ParentComponentNameId,
                        principalSchema: "HRMS",
                        principalTable: "SalaryComponents",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SalaryOnHolds",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpId = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    PayAction = table.Column<int>(type: "int", nullable: false),
                    StartPeriod = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalaryOnHolds", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SalaryRevisions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignmentId = table.Column<int>(type: "int", nullable: false),
                    GrossSalary = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveDate = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalaryRevisions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SalaryStructures",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalaryStructures", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SchoolBrandings",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    LogoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AddressLine1 = table.Column<string>(type: "nvarchar(240)", maxLength: 240, nullable: true),
                    AddressLine2 = table.Column<string>(type: "nvarchar(240)", maxLength: 240, nullable: true),
                    City = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    State = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Pincode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    FooterNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchoolBrandings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserEmergencyContact",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Relationship = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PhoneNumber = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    AlternatePhoneNumber = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserEmergencyContact", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WFOCount",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WfoDateYear = table.Column<int>(type: "int", nullable: false),
                    WfoDateMonth = table.Column<int>(type: "int", nullable: false),
                    Count = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WFOCount", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WorkDetails",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DocumentType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    VerifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VerifiedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    VerifiedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FilePath = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkDetails", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WorkWeeks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    OffDay = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RuleName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    HalfDay = table.Column<bool>(type: "bit", nullable: true),
                    Day1 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day2 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day3 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day4 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day5 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day6 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day7 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day8 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day9 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day10 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day11 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day12 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day13 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day14 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day15 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day16 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day17 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day18 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day19 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day20 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day21 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day22 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day23 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day24 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day25 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day26 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day27 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day28 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day29 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day30 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day31 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day32 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day33 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day34 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Day35 = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkWeeks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Adhocs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    employeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    AdhocEarningId = table.Column<int>(type: "int", nullable: true),
                    AdhocDeductionId = table.Column<int>(type: "int", nullable: true),
                    CmpType = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    FirstName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MiddleName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastName = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Adhocs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Adhocs_AdhocDeductions_AdhocDeductionId",
                        column: x => x.AdhocDeductionId,
                        principalTable: "AdhocDeductions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Adhocs_AdhocEarnings_AdhocEarningId",
                        column: x => x.AdhocEarningId,
                        principalTable: "AdhocEarnings",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AssignAttendanceRules",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DesignationId = table.Column<int>(type: "int", nullable: false),
                    AttendanceRuleId = table.Column<int>(type: "int", nullable: true),
                    EffectiveDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssignAttendanceRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssignAttendanceRules_AttendanceRules_AttendanceRuleId",
                        column: x => x.AttendanceRuleId,
                        principalSchema: "HRMS",
                        principalTable: "AttendanceRules",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "EmployeeBranchAssignments",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchLocationId = table.Column<int>(type: "int", nullable: false),
                    AssignedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeBranchAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeeBranchAssignments_CompanyBranchLocations_BranchLocationId",
                        column: x => x.BranchLocationId,
                        principalSchema: "HRMS",
                        principalTable: "CompanyBranchLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AssignRules",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleId = table.Column<int>(type: "int", nullable: false),
                    EffectiveDate = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    RulesAppliedId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssignRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssignRules_CompanyRules_RulesAppliedId",
                        column: x => x.RulesAppliedId,
                        principalSchema: "HRMS",
                        principalTable: "CompanyRules",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CertificateDownloadLogs",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CertificateId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DownloadDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CertificateDownloadLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CertificateDownloadLogs_ExperienceCertificates_CertificateId",
                        column: x => x.CertificateId,
                        principalSchema: "HRMS",
                        principalTable: "ExperienceCertificates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PayRegisterItems",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PayRegisterId = table.Column<int>(type: "int", nullable: false),
                    ComponentId = table.Column<int>(type: "int", nullable: false),
                    ComponentName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsManual = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayRegisterItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PayRegisterItems_PayRegisters_PayRegisterId",
                        column: x => x.PayRegisterId,
                        principalSchema: "HRMS",
                        principalTable: "PayRegisters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CompOffs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PunchId = table.Column<int>(type: "int", nullable: true),
                    CreditedLeaves = table.Column<decimal>(type: "decimal(10,2)", precision: 18, scale: 2, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "date", nullable: false, defaultValueSql: "GETDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompOffs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompOffs_Punchs_PunchId",
                        column: x => x.PunchId,
                        principalSchema: "HRMS",
                        principalTable: "Punchs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "PenaltyLog",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PunchId = table.Column<int>(type: "int", nullable: true),
                    AnomalyType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PenaltyType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LeaveType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Deduction = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Month = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PenaltyLog", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PenaltyLog_Punchs_PunchId",
                        column: x => x.PunchId,
                        principalSchema: "HRMS",
                        principalTable: "Punchs",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SalaryRevisionItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SalaryRevisionId = table.Column<int>(type: "int", nullable: false),
                    ComponentId = table.Column<int>(type: "int", nullable: false),
                    ComponentName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsManual = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalaryRevisionItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalaryRevisionItems_SalaryRevisions_SalaryRevisionId",
                        column: x => x.SalaryRevisionId,
                        principalTable: "SalaryRevisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AssignSalaryStructures",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    employeeId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<int>(type: "int", nullable: false),
                    StructureId = table.Column<int>(type: "int", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveFrom = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EffectiveTo = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssignSalaryStructures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssignSalaryStructures_SalaryStructures_StructureId",
                        column: x => x.StructureId,
                        principalSchema: "HRMS",
                        principalTable: "SalaryStructures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SalaryStructureItems",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StructureId = table.Column<int>(type: "int", nullable: false),
                    ComponentId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsManual = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalaryStructureItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalaryStructureItems_SalaryComponents_ComponentId",
                        column: x => x.ComponentId,
                        principalSchema: "HRMS",
                        principalTable: "SalaryComponents",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SalaryStructureItems_SalaryStructures_StructureId",
                        column: x => x.StructureId,
                        principalSchema: "HRMS",
                        principalTable: "SalaryStructures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AssignWorkWeeks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkWeekRuleId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EffectiveFrom = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssignWorkWeeks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssignWorkWeeks_WorkWeeks_WorkWeekRuleId",
                        column: x => x.WorkWeekRuleId,
                        principalTable: "WorkWeeks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StaffLeaves",
                schema: "HRMS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LeaveType = table.Column<int>(type: "int", nullable: true),
                    LeaveNameId = table.Column<int>(type: "int", nullable: true),
                    StrtDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SelectHalf1 = table.Column<int>(type: "int", maxLength: 50, nullable: true),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SelectHalf2 = table.Column<int>(type: "int", maxLength: 50, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    AppliedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Days = table.Column<float>(type: "real", nullable: true),
                    CancelRequested = table.Column<bool>(type: "bit", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Rejected = table.Column<bool>(type: "bit", nullable: false),
                    UserEmail = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Username = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ManagerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ManagerComment = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ManagerDecisionDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ManagerApprovalStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AdminApprovalStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AdminComment = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AdminDecisionDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AdminRejectionReason = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ManagerRejectionReason = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PunchDataId = table.Column<int>(type: "int", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffLeaves", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StaffLeaves_AssignRules_LeaveNameId",
                        column: x => x.LeaveNameId,
                        principalSchema: "HRMS",
                        principalTable: "AssignRules",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StaffLeaves_Punchs_PunchDataId",
                        column: x => x.PunchDataId,
                        principalSchema: "HRMS",
                        principalTable: "Punchs",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdhocDeductions_AdminId_ComponentName",
                table: "AdhocDeductions",
                columns: new[] { "AdminId", "ComponentName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdhocEarnings_AdminId_ComponentName",
                table: "AdhocEarnings",
                columns: new[] { "AdminId", "ComponentName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Adhocs_AdhocDeductionId",
                table: "Adhocs",
                column: "AdhocDeductionId");

            migrationBuilder.CreateIndex(
                name: "IX_Adhocs_AdhocEarningId",
                table: "Adhocs",
                column: "AdhocEarningId");

            migrationBuilder.CreateIndex(
                name: "UX_Adhoc_Deduction_User_Month",
                table: "Adhocs",
                columns: new[] { "UserId", "Year", "Month", "CmpType", "AdhocDeductionId" },
                unique: true,
                filter: "[CmpType] = 1 AND [AdhocDeductionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Adhoc_Earning_User_Month",
                table: "Adhocs",
                columns: new[] { "UserId", "Year", "Month", "CmpType", "AdhocEarningId" },
                unique: true,
                filter: "[CmpType] = 0 AND [AdhocEarningId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AssignAttendanceRules_AttendanceRuleId",
                schema: "HRMS",
                table: "AssignAttendanceRules",
                column: "AttendanceRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_AssignRules_RulesAppliedId",
                schema: "HRMS",
                table: "AssignRules",
                column: "RulesAppliedId");

            migrationBuilder.CreateIndex(
                name: "IX_AssignSalaryStructures_StructureId_EffectiveFrom",
                schema: "HRMS",
                table: "AssignSalaryStructures",
                columns: new[] { "StructureId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_AssignSalaryStructures_UserId",
                schema: "HRMS",
                table: "AssignSalaryStructures",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AssignSalaryStructures_UserId_IsActive",
                schema: "HRMS",
                table: "AssignSalaryStructures",
                columns: new[] { "UserId", "IsActive" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AssignWorkWeeks_UserId",
                table: "AssignWorkWeeks",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AssignWorkWeeks_UserId_WorkWeekRuleId",
                table: "AssignWorkWeeks",
                columns: new[] { "UserId", "WorkWeekRuleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssignWorkWeeks_WorkWeekRuleId",
                table: "AssignWorkWeeks",
                column: "WorkWeekRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_CertificateDownloadLogs_CertificateId",
                schema: "HRMS",
                table: "CertificateDownloadLogs",
                column: "CertificateId");

            migrationBuilder.CreateIndex(
                name: "IX_Certifications_UserId_CourseType_CertificationTitle",
                schema: "HRMS",
                table: "Certifications",
                columns: new[] { "UserId", "CourseType", "CertificationTitle" });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyProfiles_AdminId_Domain",
                schema: "HRMS",
                table: "CompanyProfiles",
                columns: new[] { "AdminId", "Domain" });

            migrationBuilder.CreateIndex(
                name: "IX_CompOffs_PunchId",
                table: "CompOffs",
                column: "PunchId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeBranchAssignments_BranchLocationId",
                schema: "HRMS",
                table: "EmployeeBranchAssignments",
                column: "BranchLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeBranchAssignments_UserId",
                schema: "HRMS",
                table: "EmployeeBranchAssignments",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeGeoFences_UserId",
                schema: "HRMS",
                table: "EmployeeGeoFences",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayRegisterItems_PayRegisterId",
                schema: "HRMS",
                table: "PayRegisterItems",
                column: "PayRegisterId");

            migrationBuilder.CreateIndex(
                name: "IX_PenaltyLog_PunchId",
                schema: "HRMS",
                table: "PenaltyLog",
                column: "PunchId");

            migrationBuilder.CreateIndex(
                name: "IX_SalaryComponents_ParentComponentNameId",
                schema: "HRMS",
                table: "SalaryComponents",
                column: "ParentComponentNameId");

            migrationBuilder.CreateIndex(
                name: "IX_SalaryRevisionItems_SalaryRevisionId",
                table: "SalaryRevisionItems",
                column: "SalaryRevisionId");

            migrationBuilder.CreateIndex(
                name: "IX_SalaryRevisions_SchoolId_AssignmentId_UserId",
                table: "SalaryRevisions",
                columns: new[] { "SchoolId", "AssignmentId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalaryStructureItems_ComponentId",
                schema: "HRMS",
                table: "SalaryStructureItems",
                column: "ComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_SalaryStructureItems_StructureId",
                schema: "HRMS",
                table: "SalaryStructureItems",
                column: "StructureId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffLeaves_LeaveNameId",
                schema: "HRMS",
                table: "StaffLeaves",
                column: "LeaveNameId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffLeaves_PunchDataId",
                schema: "HRMS",
                table: "StaffLeaves",
                column: "PunchDataId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkDetails_UserId_CompanyName_DocumentType",
                schema: "HRMS",
                table: "WorkDetails",
                columns: new[] { "UserId", "CompanyName", "DocumentType" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkWeeks_RuleName",
                table: "WorkWeeks",
                column: "RuleName");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Adhocs");

            migrationBuilder.DropTable(
                name: "AssignAttendanceRules",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "AssignRuleCompanyRules");

            migrationBuilder.DropTable(
                name: "AssignSalaryStructures",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "AssignWorkWeeks");

            migrationBuilder.DropTable(
                name: "BankAccounts",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "CertificateDownloadLogs",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "Certifications",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "CompanyPolicies",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "CompanyProfiles",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "CompOffs");

            migrationBuilder.DropTable(
                name: "EducationalQualifications",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "EmployeeBranchAssignments",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "EmployeeGeoFences",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "FamilyMembers",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "IdProofs",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "LeaveBalance");

            migrationBuilder.DropTable(
                name: "MyProfiles",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "PayRegisterItems",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "PayrollAttendances");

            migrationBuilder.DropTable(
                name: "PenaltyLog",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "Reimbursements");

            migrationBuilder.DropTable(
                name: "ResignationForm",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "Runpayroll_lop",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "SalaryOnHolds",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "SalaryRevisionItems");

            migrationBuilder.DropTable(
                name: "SalaryStructureItems",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "SchoolBrandings",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "StaffLeaves",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "UserEmergencyContact",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "WFOCount",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "WorkDetails",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "AdhocDeductions");

            migrationBuilder.DropTable(
                name: "AdhocEarnings");

            migrationBuilder.DropTable(
                name: "AttendanceRules",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "WorkWeeks");

            migrationBuilder.DropTable(
                name: "ExperienceCertificates",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "CompanyBranchLocations",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "PayRegisters",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "SalaryRevisions");

            migrationBuilder.DropTable(
                name: "SalaryComponents",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "SalaryStructures",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "AssignRules",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "Punchs",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "CompanyRules",
                schema: "HRMS");
        }
    }
}
