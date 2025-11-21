using Newtonsoft.Json;
using System;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.Adhoc
{
    public class AdhocDto
    {
        public int Id { get; set; }
        public string? employeeId { get; set; }
        public int? SchoolId { get; set; }
        public Guid? UserId { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public AdhocComponentType CmpType { get; set; }
        public int? AdhocEarningId { get; set; }
        public string? EarningName { get; set; }
        public int? AdhocDeductionId { get; set; }
        public string? DeductionName { get; set; }
        public decimal Amount { get; set; }
        public DateTime? CreatedDate { get; set; }
        public int? Year { get;set; }
        public int? Month { get;set; }
    }

    public class AdhocCreateDto
    {
        public int SchoolId { get; set; }
        [Required] public Guid AdminId { get; set; }
        [Required] public Guid UserId { get; set; }
        [Required] public AdhocComponentType CmpType { get; set; }

        // required based on CmpType (validated in service)
        public int? AdhocEarningId { get; set; }
        public int? AdhocDeductionId { get; set; }

        // Validate >= 0 using decimal range
        [Range(typeof(decimal), "0", "99999999")]
        public decimal Amount { get; set; }

        // Either provide CreatedDate OR Year+Month; service will normalize to first day of month (UTC)
        public DateTime? CreatedDate { get; set; }

        [Range(2025, 2030)] public int? Year { get; set; }
        [Range(1, 12)] public int? Month { get; set; }
    }

    public class AdhocUpdateDto
    {
        public int SchoolId { get; set; }
        [Required] public Guid AdminId { get; set; }
        public AdhocComponentType CmpType { get; set; }
        public int? AdhocEarningId { get; set; }
        public int? AdhocDeductionId { get; set; }

        [Range(typeof(decimal), "0", "9999999")]
        public decimal Amount { get; set; }

        public DateTime? CreatedDate { get; set; }
        [Range(2025, 2030)] public int? Year { get; set; }
        [Range(1, 12)] public int? Month { get; set; }
    }
}
