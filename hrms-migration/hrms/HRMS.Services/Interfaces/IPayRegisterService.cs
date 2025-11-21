    using HRMS.Entity.DTO.PayRegisterDTO;
    using HRMS.Services.Common.Behaviors;
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;


namespace HRMS.Services.Interfaces
{
    public interface IPayRegisterService
    {
        Task<Result<IEnumerable<PayRegisterRowDto>>> GetBySchoolAsync(int schoolId, int year, int month);
        Task<Result<PayRegisterDetailDto?>> GetByUserAsync(Guid userId, int year, int month);
        Task<int> CalculateByIdsAsync(int schoolId, int year, int month, IEnumerable<int> payRegisterIds);
        Task<int> RevertByIdsAsync(int schoolId, int year, int month, IEnumerable<int> payRegisterIds);
        Task<(int updated, int skipped)> RunPayrollByIdsAsync(int schoolId, int year, int month, IEnumerable<int> payRegisterIds);
        Task<(int updated, int skipped)> GeneratePayslipByIdsAsync(int schoolId, int year, int month, IEnumerable<int> payRegisterIds);
        Task<(int updated, int skipped)> SetPayoutStatusByIdsAsync(int schoolId, int year, int month, IEnumerable<int> payRegisterIds, string payoutStatus);
        Task<Result<byte[]>> GeneratePayslipAsync(Guid userId, int schoolId, int year, int month, CancellationToken ct = default);

        Task<Result<byte[]>> ExportSchoolPayrollCsvAsync(int schoolId, int year, int month, CancellationToken ct = default);
        Task<Result<byte[]>> ExportSchoolPayrollCsvForUsersAsync(int schoolId, int year, int month, IEnumerable<Guid> selectedUserIds, CancellationToken ct = default);
    
}
}
