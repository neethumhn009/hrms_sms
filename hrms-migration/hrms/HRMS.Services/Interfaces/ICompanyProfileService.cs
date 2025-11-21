using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using HRMS.Entity.DTO.CompanyProfileDTO;

namespace HRMS.Services.Interfaces
{
    public interface ICompanyProfileService
    {
        Task<IEnumerable<CompanyProfileDto>> GetAllAsync();
        Task<IEnumerable<CompanyProfileDto>> GetByAdminAsync(int adminId);
        Task<CompanyProfileDto?> GetByIdAsync(int id);
        Task<CompanyProfileDto> CreateAsync(CompanyProfileCreateDto dto);
        Task<CompanyProfileDto?> UpdateAsync(int id, CompanyProfileUpdateDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
