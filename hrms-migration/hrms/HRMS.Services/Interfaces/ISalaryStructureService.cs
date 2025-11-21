using HRMS.Entity.DTO.SalaryStructureDTO;
using HRMS.Services.Common.Behaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace HRMS.Services.Interfaces
{
    public interface ISalaryStructureService
    {
        Task<Result<SalaryStructureDto>> CreateAsync(SalaryStructureCreateDto dto);
        Task<Result<IEnumerable<SalaryStructureDto>>> GetBySchoolAsync(int schoolId);
        Task<Result<SalaryStructureDto?>> PatchAsync(int id, SalaryStructurePatchDto dto);
        Task<Result<SalaryStructureDto?>> AddItemsAsync(int id, IReadOnlyCollection<SalaryStructureItemCreateDto> items, int schoolId);
        //Task<Result<bool>> UpdateItemAmountAsync(int id, int itemId, decimal amount, int schoolId, Guid adminId);
        Task<Result<bool>> RemoveItemAsync(int id, int itemId, int schoolId);

        Task<Result<bool>> DeleteAsync(int id, int schoolId);

    }
}
