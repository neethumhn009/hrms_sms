
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{

    
    public class Adhoc
    {
        [Key] public int Id { get; set; }
        public string? employeeId { get; set; }
        public Guid UserId { get; set; }
        public int SchoolId { get; set; }
        public int? AdhocEarningId { get; set; }
        [ForeignKey(nameof(AdhocEarningId))] public virtual AdhocEarning? AdhocEarning { get; set; }

        public int? AdhocDeductionId { get; set; }
        [ForeignKey(nameof(AdhocDeductionId))] public virtual AdhocDeduction? AdhocDeduction { get; set; }

        public AdhocComponentType CmpType { get; set; }
        public decimal Amount { get; set; }

        // Store first day of the month (service enforces this)
        public DateTime? CreatedDate { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }

        // (optional user enrichment)
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }

    }
}

public enum AdhocComponentType { Earning, Deduction }
