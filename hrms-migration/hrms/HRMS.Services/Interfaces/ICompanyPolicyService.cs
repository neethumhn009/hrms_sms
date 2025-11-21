using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HRMS.Entity.DTO.CompanyPolicyDTO;
using Microsoft.EntityFrameworkCore;

namespace HRMS.Services.Interfaces
{
    public interface ICompanyPolicyService
    {
        Task<IEnumerable<CompanyPolicyDto>> GetAllAsync();
        Task<IEnumerable<CompanyPolicyDto>> GetByAdminAsync(int adminId);
        Task<CompanyPolicyDto?> GetByIdAsync(int id);
        Task<CompanyPolicyDto> CreateAsync(CompanyPolicyCreateDto dto);
        Task<CompanyPolicyDto?> UpdateAsync(int id, CompanyPolicyUpdateDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
