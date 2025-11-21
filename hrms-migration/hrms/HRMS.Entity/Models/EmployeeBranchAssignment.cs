using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("EmployeeBranchAssignments", Schema = "HRMS")]
    public class EmployeeBranchAssignment
    {
        [Key] public int Id { get; set; }

        [Required] public Guid UserId { get; set; }

        [Required, ForeignKey(nameof(Branch))]
        public int BranchLocationId { get; set; }

        public CompanyBranchLocation? Branch { get; set; }

        public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
