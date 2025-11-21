using HRMS.Entity.DTO.SalaryRevisionDTO;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Services.Interfaces
{
    public interface ISalaryRevisionService
    {
        Task<Result<SalaryRevisionDto?>> GetRevisionByUserAsync(Guid userId, int schoolId);
        //Task<Result<IEnumerable<SalaryRevisionDto>>> GetAllBySchoolAsync(int schoolId);
        Task<Result<IEnumerable<SalaryRevisionDto>>> GetAllBySchoolAsync(int schoolId, int year, int month);
        Task<Result<bool>> UpdateSalaryRevisionAsync(int assignmentId, EditSalaryRevisionDto dto);

    }
}