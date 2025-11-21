
using HRMS.Entity.DTO.PunchDTO;
using HRMS.Entity.Models;
using SMSystem.Entity.ModelDTO.PunchDTO;
using static SMSystem.Services.Repository.PunchService;

namespace SMSystem.Services.Interfaces
{
    public interface IPunchService
    {
        Task<IEnumerable<PunchResponseDto>> GetAllAsync(Guid userId, CancellationToken cancellationToken);
        Task<PunchResponseDto> GetByIdAsync(int id);
        Task<PunchResponseDto> CreateAsync(CreatePunchDTO dto, string clientIpAddress, CancellationToken ct = default);
        Task<PunchResponseDto> UpdateAsync(int id, PunchRequestDto dto, string clientIpAddress, CancellationToken ct = default); 
        //Task<bool> RevertCompOffAsync(int punchId);
        Task<bool> RevertPenaltyRevertedAsync(int punchId);
        Task<bool> MarkRequestedAsync(int punchId);
        Task<bool> ApprovedAsync(int punchId);
        Task<bool> RejectedAsync(int punchId);
        Task<bool> DeleteAsync(int id);

        Task<(bool Allowed, string Message)> VerifyGeoFenceAsync(Guid userId, WfhOrWfo wfhOrWfo, double lat, double lon, CancellationToken ct = default);
        Task<PunchResponseDto> GeoClockInAsync(GeoPunchRequestDto dto, string clientIpAddress, CancellationToken ct = default);
        Task<PunchResponseDto> GeoClockOutAsync(GeoPunchRequestDto dto, string clientIpAddress, CancellationToken ct = default);
        Task<PunchResponseDto> GeoSecondClockInAsync(GeoPunchRequestDto dto, string clientIpAddress, CancellationToken ct = default);
        Task<PunchResponseDto> GeoSecondClockOutAsync(GeoPunchRequestDto dto, string clientIpAddress, CancellationToken ct = default);
        Task<MonthlyPunchReportDto> GetAllByUserForMonthAsync(Guid userId, int? year, int? month, CancellationToken ct = default);
        Task<BackfillResult> MarkAbsencesForDateAsync(
    DateTime forDateLocal,
    bool skipOffAndHolidaysAndFullLeave = true,
    CancellationToken ct = default);


    }
}
