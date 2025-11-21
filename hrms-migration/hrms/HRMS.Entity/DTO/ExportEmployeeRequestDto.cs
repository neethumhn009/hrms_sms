using System;
using System.Collections.Generic;

namespace HRMS.Entity.DTO
{
    public class ExportEmployeeRequestDto
    {
        public List<Guid>? EmployeeIds { get; set; } // null means all employees
        
        // Optional fields to include
        public bool IncludeMaritalStatus { get; set; }
        public bool IncludeCurrentAddress { get; set; }
        public bool IncludePermanentAddress { get; set; }
        public bool IncludeBloodGroup { get; set; }
        public bool IncludeEducationalInfo { get; set; }
        public bool IncludeFamilyMembers { get; set; }
        public bool IncludeIdProof { get; set; }
        public bool IncludeWorkHistory { get; set; }
        public bool IncludeLeaveRules { get; set; }
        public bool IncludeAttendanceRules { get; set; }
        public bool IncludeLastWorkingDay { get; set; }
    }
}
