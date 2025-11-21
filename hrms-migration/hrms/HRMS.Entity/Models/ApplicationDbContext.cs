using Domain.Entities;
using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.notificationDTO;
using HRMS.Entity.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }
        public DbSet<ResignationForm> ResignationForms { get; set; } = default!;
        //public DbSet<User> Users { get; set; }
        //public DbSet<StaffDepartment> StaffDepartment { get; set; }
        //public DbSet<StaffDesignation> StaffDesignation { get; set; }
        //public DbSet<Subdepartment> Subdepartments { get; set; }
        //public DbSet<Job> Jobs { get; set; }
        //public DbSet<Worklocation> Worklocations { get; set; }
        public DbSet<CompanyProfile> CompanyProfiles { get; set; }
        public DbSet<MyProfile> MyProfiles { get; set; }
        public DbSet<AttendanceRule> AttendanceRules { get; set; }
        public DbSet<AssignAttendanceRule> AssignAttendanceRules { get; set; }
        public DbSet<Punch> Punches { get; set; }
        public DbSet<StaffLeave> StaffLeave { get; set; } = default!;
        public DbSet<CompanyRules> CompanyRules { get; set; }
        public DbSet<CompanyPolicy> CompanyPolicies { get; set; } = default!;
        public DbSet<BankAccount> BankAccounts { get; set; } = default!;
        public DbSet<CompOff> CompOffs { get; set; } = default!;
        public DbSet<Adhoc> Adhocs { get; set; }
        public DbSet<AdhocEarning> AdhocEarnings { get; set; }
        public DbSet<AdhocDeduction> AdhocDeductions { get; set; }
        public DbSet<SalaryStructure> SalaryStructures { get; set; }
        public DbSet<SalaryStructureItem> SalaryStructureItems { get; set; }
        public DbSet<SalaryComponent> SalaryComponents { get; set; }
        public DbSet<AssignSalaryStructure> AssignSalaryStructures { get; set; }
        public DbSet<Reimbursement> Reimbursements { get; set; }
        public DbSet<RunpayrollLop> RunpayrollLops { get; set; }
        //public DbSet<WfoCount> WfoCounts { get; set; }
        public DbSet<SalaryRevision> SalaryRevisions { get; set; }
        public DbSet<SalaryRevisionItem> SalaryRevisionItems { get; set; }
        public DbSet<PayrollAttendance> PayrollAttendances { get; set; }
        public DbSet<SalaryOnHold> SalaryOnHolds { get; set; }
        public DbSet<ExperienceCertificate> ExperienceCertificates { get; set; }
        public DbSet<CertificateDownloadLog> CertificateDownloadLogs { get; set; }
        public DbSet<EducationalQualification> EducationalQualifications { get; set; }
        public DbSet<FamilyMember> FamilyMembers { get; set; }
        public DbSet<UserEmergencyContact> EmergencyContacts { get; set; }
        public DbSet<IdProof> IdProofs { get; set; }
        public DbSet<Certification> Certifications { get; set; }
        public DbSet<WorkDetail> WorkDetails { get; set; }
        public DbSet<PenaltyLog> PenaltyLogs { get; set; }
        public DbSet<AssignRule> AssignRules { get; set; }
        
        public DbSet<WorkWeek> WorkWeeks { get; set; }
        public DbSet<AssignWorkWeek> AssignWorkWeeks { get; set; }

        // ADD THIS FOR REPOSITORY SUPPORT:
        public DbSet<AssignRuleCompanyRule> AssignRuleCompanyRules { get; set; } // <-- fix for querying join table
        public DbSet<StaffLeave> Leaves { get; set; }
        public DbSet<AssignRule> AssignRule { get; set; }
        public DbSet<CompanyRules> CompanyRule { get; set; }
        public DbSet<LeaveBalance> LeaveBalance { get; set; }
        public DbSet<PayRegister> PayRegisters { get; set; } = null!;
        public DbSet<PayRegisterItem> PayRegisterItems { get; set; } = null!;
        public DbSet<EmployeeGeoFence> EmployeeGeoFences { get; set; }
        public DbSet<CompanyBranchLocation> CompanyBranchLocations { get; set; }
        public DbSet<EmployeeBranchAssignment> EmployeeBranchAssignments { get; set; }
        public DbSet<SchoolBranding> SchoolBrandings { get; set; } = default!;

        public DbSet<VerificationStatus> VerificationStatuses { get; set; } = default!;
        public DbSet<ReportingManagerRow> ReportingManagersMap { get; set; }

        public DbSet<Notification>Notifications { get; set; } = default!;
        protected override void ConfigureConventions(ModelConfigurationBuilder builder)
        {
            // default for ALL decimals and nullable decimals
            builder.Properties<decimal>().HavePrecision(18, 2);
            builder.Properties<decimal?>().HavePrecision(18, 2);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<ResignationForm>(e =>
            {
                e.Property(x => x.Status)
                 .HasConversion<string>()
                 .HasMaxLength(50);

                e.Property(x => x.Reason)
                 .HasConversion<string>()
                 .HasMaxLength(100);
            });
            modelBuilder.Entity<CompanyProfile>(e =>
            {
                e.Property(x => x.TypeOfCompany)
                 .HasConversion<string>()
                 .HasMaxLength(50);
                e.HasIndex(x => new { x.AdminId, x.Domain }).IsUnique(false);
            });

            modelBuilder.Entity<PayRegister>(e =>
            {
                e.Property(x => x.PayoutStatus)
                 .HasConversion<int>()           
                 .HasDefaultValue(PayoutStatus.Unpaid);
            });

            // Many-to-many mapping using explicit join entity
            modelBuilder.Entity<AssignRuleCompanyRule>(e =>
            {
                e.ToTable("AssignRuleCompanyRules");
                e.HasKey(x => x.Id); // Ensure PK

                e.Property(x => x.LeaveBalance).HasMaxLength(20);

                // Relations (if you ever want navigation, but not required for querying)
                // e.HasOne(x => x.AssignRule).WithMany().HasForeignKey(x => x.AssignRuleId);
                // e.HasOne(x => x.CompanyRules).WithMany().HasForeignKey(x => x.CompanyRulesId);
            });

            // If you want to keep the many-to-many, you can also keep the following, but only if needed:
            modelBuilder.Entity<AssignRuleCompanyRule>(e =>
            {
                e.ToTable("AssignRuleCompanyRules");
                e.HasKey(x => x.Id); // PK for EF tracking, add Id property in your entity

                e.Property(x => x.CompanyRulesId).IsRequired();
                e.Property(x => x.AssignRuleId).IsRequired();
                e.Property(x => x.LeaveBalance).HasMaxLength(20);
            });
            modelBuilder.Entity<ReportingManagerRow>(b =>
            {
                b.HasNoKey();
                b.ToTable("ReportingManagers", "dbo", t => t.ExcludeFromMigrations());
                // If your schema is dbo: b.ToTable("ReportingManagers", "dbo", t => t.ExcludeFromMigrations());
            });


            modelBuilder.Entity<CompOff>(e =>
            {
                e.ToTable("CompOffs");
                e.Property(x => x.CreditedLeaves)
                 .HasColumnType("decimal(10,2)");

                e.Property(x => x.CreatedAt)
                 .HasColumnType("date")
                 .HasDefaultValueSql("GETDATE()");

                e.HasOne(x => x.Punch)
                 .WithMany()
                 .HasForeignKey(x => x.PunchId)
                 .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<Adhoc>()
                .HasIndex(a => new { a.UserId, a.Year, a.Month, a.CmpType, a.AdhocEarningId })
                .HasDatabaseName("UX_Adhoc_Earning_User_Month")
                .IsUnique()
                .HasFilter("[CmpType] = 0 AND [AdhocEarningId] IS NOT NULL"); // SQL Server: Earning = 0

            // Deduction unique index: (UserId, Year, Month, CmpType, AdhocDeductionId) when type=Deduction
            modelBuilder.Entity<Adhoc>()
                .HasIndex(a => new { a.UserId, a.Year, a.Month, a.CmpType, a.AdhocDeductionId })
                .HasDatabaseName("UX_Adhoc_Deduction_User_Month")
                .IsUnique()
                .HasFilter("[CmpType] = 1 AND [AdhocDeductionId] IS NOT NULL"); // SQL Server: Deduction = 1

            modelBuilder.Entity<AdhocEarning>(e =>
            {
                e.Property(x => x.ComponentName).HasMaxLength(50);
                e.HasIndex(x => new { x.AdminId, x.ComponentName }).IsUnique();
            });

            modelBuilder.Entity<AdhocDeduction>(e =>
            {
                e.Property(x => x.ComponentName).HasMaxLength(50);
                e.HasIndex(x => new { x.AdminId, x.ComponentName }).IsUnique();
            });
            modelBuilder.Entity<SalaryComponent>()
                .HasOne(c => c.ParentComponentName)
                .WithMany()
                .HasForeignKey(c => c.ParentComponentNameId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<SalaryStructureItem>()
                .HasOne(i => i.Structure)
                .WithMany(s => s.Items)
                .HasForeignKey(i => i.StructureId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<SalaryStructureItem>()
                .HasOne(i => i.Component)
                .WithMany()
                .HasForeignKey(i => i.ComponentId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<AssignSalaryStructure>()
                .HasIndex(x => new { x.UserId, x.IsActive })
                .HasFilter("[IsActive] = 1")
                .IsUnique();

            modelBuilder.Entity<AssignSalaryStructure>()
                .HasIndex(x => x.UserId);
            modelBuilder.Entity<AssignSalaryStructure>()
                .HasIndex(x => new { x.StructureId, x.EffectiveFrom });

            modelBuilder.Entity<SalaryRevision>()
                 .HasIndex(r => new { r.SchoolId, r.AssignmentId, r.UserId })
                 .IsUnique();

            modelBuilder.Entity<Reimbursement>(e =>
            {
                e.ToTable("Reimbursements");
                e.Property(x => x.Component).HasMaxLength(50);
                e.Property(x => x.DocumentPath).HasMaxLength(255);
                e.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
                e.Property(x => x.CreatedDate).HasColumnType("datetime2")
                                              .HasDefaultValueSql("GETUTCDATE()");
            });

            modelBuilder.Entity<Certification>(e =>
            {
                e.Property(c => c.CourseType).HasConversion<string>().HasMaxLength(30);
                e.HasIndex(c => new { c.UserId, c.CourseType, c.CertificationTitle });
            });
            modelBuilder.Entity<WorkDetail>(e =>
            {
                e.Property(w => w.DocumentType).HasConversion<string>().HasMaxLength(40);
                e.HasIndex(w => new { w.UserId, w.CompanyName, w.DocumentType });
            });

            modelBuilder.Entity<WorkWeek>(e =>
            {
                e.ToTable("WorkWeeks");
                e.HasIndex(x => x.RuleName);
            });

            modelBuilder.Entity<AssignWorkWeek>(e =>
            {
                e.ToTable("AssignWorkWeeks");

                e.HasOne(a => a.WorkWeekRule)
                 .WithMany()
                 .HasForeignKey(a => a.WorkWeekRuleId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(a => a.UserId);
                e.HasIndex(a => a.WorkWeekRuleId);
                e.HasIndex(a => new { a.UserId, a.WorkWeekRuleId }).IsUnique();
            });

            // Configure LeaveBalance entity: set UserId as PK and basic column constraints.
            modelBuilder.Entity<LeaveBalance>(e =>
            {
                // Use UserId as the primary key for the LeaveBalance table
                e.HasKey(lb => lb.UserId);

                // Optional: explicit table name
                e.ToTable("LeaveBalance");

                // Column constraints to avoid unbounded strings
                e.Property(lb => lb.EmployeeCode).HasMaxLength(50);
                e.Property(lb => lb.EmployeeName).HasMaxLength(200);
                e.Property(lb => lb.Department).HasMaxLength(100);
                e.Property(lb => lb.Location).HasMaxLength(100);
                e.Property(lb => lb.LeaveType).HasMaxLength(100);
            });

            modelBuilder.Entity<AttendanceRule>()
               .Property(p => p.RuleName)
               .IsRequired()
               .HasMaxLength(100);

            modelBuilder.Entity<EmployeeGeoFence>()
                .HasIndex(x => x.UserId)
                .IsUnique(); // one record per user

            modelBuilder.Entity<CompanyBranchLocation>()
                .Property(p => p.Name)
                .HasMaxLength(200)
                .IsRequired();

            modelBuilder.Entity<EmployeeBranchAssignment>()
                .HasIndex(x => x.UserId)
                .IsUnique(); // one active branch per user

            modelBuilder.Entity<EmployeeBranchAssignment>()
                .HasOne(e => e.Branch)
                .WithMany()
                .HasForeignKey(e => e.BranchLocationId)
                .OnDelete(DeleteBehavior.Restrict);


            modelBuilder.Entity<PayrollAttendance>()
                 .HasKey(p => p.Id);

            modelBuilder.Entity<PayrollAttendance>()
                .Property(p => p.Id)
                .ValueGeneratedOnAdd();
        }

    }
}