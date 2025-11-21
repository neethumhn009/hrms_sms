using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using HRMS.Entity.DTO.AttendanceDTO;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Services.Interfaces
{
    public interface IPayrollAttendanceService
    {
        Task<Result<List<AttendanceSummaryDto>>> GetMonthlyAttendanceBySchoolAsync(int schoolId, int year, int month);
        Task<Result<AttendanceSummaryDto>> UpdateAsync(UpdateAttendanceDto dto, int? year = null, int? month = null);

    }
}

