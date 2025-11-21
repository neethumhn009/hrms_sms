using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using HRMS.Entity.DTO.DesignationDTO;

namespace HRMS.Services.Interfaces
{
    public interface IDesignationService
    {
        Task<IEnumerable<DesignationDto>> GetAllAsync();
        Task<IEnumerable<DesignationDto>> GetByAdminAsync(Guid adminId);
        Task<DesignationDto?> GetByIdAsync(int id);
        Task<DesignationDto> CreateAsync(DesignationCreateDto dto);
        Task<DesignationDto?> UpdateAsync(int id, DesignationUpdateDto dto);
        Task<bool> DeleteAsync(int id);
    }
}

