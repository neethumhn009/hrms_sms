using HRMS.Entity.Models;
using System;
using System.Collections.Generic;
using HRMS.Entity.Common.Enum;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;



namespace HRMS.Entity.Models
{
    [Table("PayRegisters", Schema = "HRMS")]
    public class PayRegister
    {
        [Key] public int Id { get; set; }
        public int SchoolId { get; set; }
        [Required] public Guid UserId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        [MaxLength(50)] public string? EmployeeId { get; set; }
        [MaxLength(80)] public string? FirstName { get; set; }
        [MaxLength(80)] public string? MiddleName { get; set; }
        [MaxLength(80)] public string? LastName { get; set; }
        public DateTime? DateOfJoining { get; set; }
        public string? Gender { get; set; }
        [MaxLength(120)] public string? Department { get; set; }
        [MaxLength(120)] public string? Designation { get; set; }
        [MaxLength(60)] public string? PanNumber { get; set; }
        [MaxLength(100)] public string? BankAccountHolderName { get; set; }
        [MaxLength(30)] public string? BankAccountNumber { get; set; }
        [MaxLength(30)] public string? BankName { get; set; }
        [MaxLength(30)] public string? BranchName { get; set; }
        [MaxLength(30)] public string? IfscCode { get; set; }
        public string? ESINo { get; set; }
        public string? PFNo { get; set; }
        public int NoOfDaysInMonth { get; set; }
        public int NoOfWorkingDays { get; set; }
        public int WfoCount { get; set; }
        public decimal LopDays { get; set; }
        public decimal NetSalary { get; set; }
        public decimal AdhocEarnings { get; set; }
        public decimal AdhocDeductions { get; set; }
        public decimal NetPay { get; set; }
        [MaxLength(30)] public string PayrollStatus { get; set; } = "Pending";
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAtUtc { get; set; }
        public PayoutStatus PayoutStatus { get; set; } = PayoutStatus.Unpaid;
        public virtual List<PayRegisterItem> Items { get; set; } = new();
    }
}
