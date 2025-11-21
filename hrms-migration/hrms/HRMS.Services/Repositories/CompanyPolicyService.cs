using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HRMS.Entity.DTO.CompanyPolicyDTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using Microsoft.EntityFrameworkCore;


namespace HRMS.Services.Repositories
{
    public class CompanyPolicyService : ICompanyPolicyService
    {
        private readonly ApplicationDbContext _db;
        public CompanyPolicyService(ApplicationDbContext db) => _db = db;

        private static CompanyPolicyDto Map(CompanyPolicy e) => new()
        {
            Id = e.Id,
            AdminId = e.AdminId,
            CompanyPolicies = e.CompanyPolicies,
            PolicyDoc = e.PolicyDoc
        };

        public async Task<IEnumerable<CompanyPolicyDto>> GetAllAsync()
        {
            var list = await _db.CompanyPolicies
                .AsNoTracking()
                .OrderByDescending(x => x.Id)
                .ToListAsync();
            return list.Select(Map);
        }

        public async Task<IEnumerable<CompanyPolicyDto>> GetByAdminAsync(int adminId)
        {
            var list = await _db.CompanyPolicies
                .AsNoTracking()
                .Where(x => x.AdminId == adminId)
                .OrderByDescending(x => x.Id)
                .ToListAsync();
            return list.Select(Map);
        }

        public async Task<CompanyPolicyDto?> GetByIdAsync(int id)
        {
            var e = await _db.CompanyPolicies.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            return e is null ? null : Map(e);
        }

        public async Task<CompanyPolicyDto> CreateAsync(CompanyPolicyCreateDto dto)
        {
            var entity = new CompanyPolicy
            {
                AdminId = dto.AdminId,
                CompanyPolicies = dto.CompanyPolicies,
                PolicyDoc = dto.PolicyDoc
            };
            _db.CompanyPolicies.Add(entity);
            await _db.SaveChangesAsync();
            return Map(entity);
        }

        public async Task<CompanyPolicyDto?> UpdateAsync(int id, CompanyPolicyUpdateDto dto)
        {
            var e = await _db.CompanyPolicies.FirstOrDefaultAsync(x => x.Id == id);
            if (e is null) return null;

            e.CompanyPolicies = dto.CompanyPolicies;
            e.PolicyDoc = dto.PolicyDoc;

            await _db.SaveChangesAsync();
            return Map(e);
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var e = await _db.CompanyPolicies.FirstOrDefaultAsync(x => x.Id == id);
            if (e is null) return false;

            _db.CompanyPolicies.Remove(e);
            await _db.SaveChangesAsync();
            return true;
        }
    }
}

