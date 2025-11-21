using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using HRMS.Entity.DTO.CompanyProfileDTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRMS.Services.Repositories
{
    public class CompanyProfileService : ICompanyProfileService
    {
        private readonly ApplicationDbContext _db;
        public CompanyProfileService(ApplicationDbContext db) => _db = db;

        private static CompanyProfileDto Map(CompanyProfile e) => new()
        {
            Id = e.Id,
            AdminId = e.AdminId,
            RegisteredCompanyName = e.RegisteredCompanyName,
            BrandName = e.BrandName,
            Website = e.Website,
            Domain = e.Domain,
            Fb = e.Fb,
            Twitter = e.Twitter,
            Linkedin = e.Linkedin,
            Logo = e.Logo,
            InverseLogo = e.InverseLogo,
            TypeOfCompany = e.TypeOfCompany
        };

        public async Task<IEnumerable<CompanyProfileDto>> GetAllAsync()
        {
            var list = await _db.CompanyProfiles
                .AsNoTracking()
                .OrderByDescending(x => x.Id)
                .ToListAsync();
            return list.Select(Map);
        }

        public async Task<IEnumerable<CompanyProfileDto>> GetByAdminAsync(int adminId)
        {
            var list = await _db.CompanyProfiles
                .AsNoTracking()
                .Where(x => x.AdminId == adminId)
                .OrderByDescending(x => x.Id)
                .ToListAsync();
            return list.Select(Map);
        }

        public async Task<CompanyProfileDto?> GetByIdAsync(int id)
        {
            var e = await _db.CompanyProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            return e is null ? null : Map(e);
        }

        public async Task<CompanyProfileDto> CreateAsync(CompanyProfileCreateDto dto)
        {
            var entity = new CompanyProfile
            {
                AdminId = dto.AdminId,
                RegisteredCompanyName = dto.RegisteredCompanyName,
                BrandName = dto.BrandName,
                Website = dto.Website,
                Domain = dto.Domain,
                Fb = dto.Fb,
                Twitter = dto.Twitter,
                Linkedin = dto.Linkedin,
                Logo = dto.Logo,
                InverseLogo = dto.InverseLogo,
                TypeOfCompany = dto.TypeOfCompany
            };

            _db.CompanyProfiles.Add(entity);
            await _db.SaveChangesAsync();
            return Map(entity);
        }

        public async Task<CompanyProfileDto?> UpdateAsync(int id, CompanyProfileUpdateDto dto)
        {
            var e = await _db.CompanyProfiles.FirstOrDefaultAsync(x => x.Id == id);
            if (e is null) return null;

            e.RegisteredCompanyName = dto.RegisteredCompanyName;
            e.BrandName = dto.BrandName;
            e.Website = dto.Website;
            e.Domain = dto.Domain;
            e.Fb = dto.Fb;
            e.Twitter = dto.Twitter;
            e.Linkedin = dto.Linkedin;
            e.Logo = dto.Logo;
            e.InverseLogo = dto.InverseLogo;
            if (dto.TypeOfCompany.HasValue) e.TypeOfCompany = dto.TypeOfCompany.Value;

            await _db.SaveChangesAsync();
            return Map(e);
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var e = await _db.CompanyProfiles.FirstOrDefaultAsync(x => x.Id == id);
            if (e is null) return false;

            _db.CompanyProfiles.Remove(e);
            await _db.SaveChangesAsync();
            return true;
        }
    }
}

