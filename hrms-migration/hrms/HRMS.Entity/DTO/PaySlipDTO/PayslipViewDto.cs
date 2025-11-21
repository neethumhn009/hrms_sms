using HRMS.Entity.Common.Enum;
using System;
using System;
using System.Collections.Generic;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.PayslipDTO
{
    public sealed class PayslipViewDto
    {
        public sealed class ItemLine
        {
            public int ComponentId { get; set; }
            public string Name { get; set; } = "";
            public decimal Amount { get; set; }
            public bool IsManual { get; set; }
            public bool IsAdd { get; set; }
            public bool IsDeduct { get; set; }
            public decimal? Ytd { get; set; }                 // placeholder if/when you add YTD
        }
        public int PayRegisterId { get; set; }
        public int SchoolId { get; set; }
        public Guid UserId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public string MonthName { get; set; } = "";
        public string GeneratedOn { get; set; } = "";
        public string FinancialYear { get; set; } = "";
        public string? EmployeeId { get; set; }
        public string? FirstName { get; set; }
        public string MiddleName { get; set; } = "";
        public string? LastName { get; set; }
        public string? Department { get; set; }
        public string? Designation { get; set; }
        public string? DateOfJoining { get; set; }
        public string? Gender { get; set; }
        public string? PanNumber { get; set; }
        public string? PFNo { get; set; }
        public string? ESINo { get; set; }
        public string? BankAccountHolderName { get; set; }
        public string? BankAccountNumber { get; set; }
        public string? BankName { get; set; }
        public string? BranchName { get; set; }
        public string? IfscCode { get; set; }
        public int NoOfDaysInMonth { get; set; }
        public int NoOfWorkingDays { get; set; }
        public int WfoCount { get; set; }
        public decimal LopDays { get; set; }
        public decimal NetSalary { get; set; }
        public decimal AdhocEarnings { get; set; }
        public decimal AdhocDeductions { get; set; }
        public decimal NetPay { get; set; }
        public string NetPayInWords { get; set; } = "";
        public ItemLine? GrossLine { get; set; }            
        public ItemLine? NetLine { get; set; }              
        public List<ItemLine> OtherItems { get; set; } = new();

        public string SchoolName { get; set; } = "";
        public string? SchoolLogoUrl { get; set; }
        public string? SchoolAddressLine { get; set; }      
        public string? ManagedByNote { get; set; }
        public string? AffiliationNote { get; set; }

        public List<ItemLine> EarningItems { get; set; } = new();
        public List<ItemLine> DeductionItems { get; set; } = new();
    }

    public sealed class SchoolDetailsResponse
    {
        public int? Id { get; set; }
        public string? SchoolName { get; set; }                    
        public string? Logo { get; set; }               
        public string? Address { get; set; }            
        public string? City { get; set; }
        public string? State { get; set; }
        public string? PinCode { get; set; }               
    }

}
