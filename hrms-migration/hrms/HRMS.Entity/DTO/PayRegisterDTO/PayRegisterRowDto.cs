using HRMS.Entity.Common.Enum;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.PayRegisterDTO
{
    public class PayRegisterRowDto
    {
        public int Id { get; set; }
        public int? SchoolId { get; set; }
        public Guid UserId { get; set; }
        public int Year { get; set; }  
        public int Month { get; set; }
        public string FinancialYear { get; set; } = "";
        public string EmployeeId { get; set; }
        public string FirstName { get; set; }
        public string MiddleName { get; set; } 
        public string LastName { get; set; }
        public string Department { get; set; }
        public string Designation { get; set; }
        public DateTime? DateOfJoining { get; set; }
        public string? Gender { get; set; }

        public int NoOfDaysInMonth { get; set; }
        public int NoOfWorkingDays { get; set; }
        public int WfoCount { get; set; }
        public decimal LopDays { get; set; }
        public decimal NetSalary { get; set; }
        public decimal AdhocEarnings { get; set; } 
        public decimal AdhocDeductions { get; set; }  
        public decimal NetPay { get; set; }
        public string PayrollStatus { get; set; } = "Pending";

        public string PanNumber { get; set; } = string.Empty;
        public string BankAccountHolderName { get; set; } = string.Empty;
        public string BankAccountNumber { get; set; } = string.Empty;
        public string BankName { get; set; } = string.Empty;
        public string BranchName { get; set; } = string.Empty;
        public string IfscCode { get; set; } = string.Empty;
        public string? ESINo { get; set; } = string.Empty;
        public string? PFNo { get; set; } = string.Empty;
        public string? PayoutStatus { get; set; }
        public bool CanEditPayout { get; set; }
        public List<PayRegisterItemDto> Items { get; set; } = new();
    }
}
