// HRMS.Entity.Models/ReportingManagerRow.cs
using System;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    // Keyless so we don't care about the SMS PK; we only read.
    [Keyless]
    [Table("ReportingManagers", Schema = "dbo")] // <-- match your actual schema/table
    public class ReportingManagerRow
    {
        public Guid EmployeeId { get; set; }
        public Guid ManagerId { get; set; }
        public int ManagerType { get; set; } // 0 = primary, 1 = secondary
        public Guid AdminId { get; set; }
    }
}
