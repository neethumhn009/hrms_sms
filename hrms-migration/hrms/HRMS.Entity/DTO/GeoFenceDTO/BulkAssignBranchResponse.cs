using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.GeoFenceDTO
{
    public class BulkAssignBranchResponse
    {
        public int TotalRequested { get; set; }
        public int Created { get; set; }
        public int Updated { get; set; }
        public int SkippedInvalidUsers { get; set; }
        public List<Guid>? InvalidUserIds { get; set; } = new();
    }

}
