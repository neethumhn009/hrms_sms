using HRMS.Entity.DTO;
namespace HRMS.Services.Interfaces
{
    public interface IExportService
    {
        Task<byte[]> ExportEmployeeDataAsync(ExportEmployeeRequestDto request, int schoolId);
    }
}
