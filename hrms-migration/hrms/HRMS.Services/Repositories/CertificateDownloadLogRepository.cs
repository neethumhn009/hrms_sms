using System.Collections.Generic;
using System.Linq;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HRMS.Services.Repositories
{
    public class CertificateDownloadLogRepository : ICertificateDownloadLogRepository
    {
        private readonly ApplicationDbContext _context;

        public CertificateDownloadLogRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<CertificateDownloadLog>> GetAllAsync()
        {
            return await _context.CertificateDownloadLogs
                .Include(c => c.Certificate)
                .OrderByDescending(c => c.DownloadDate)
                .ToListAsync();
        }

        public async Task<CertificateDownloadLog?> GetByIdAsync(int id)
        {
            return await _context.CertificateDownloadLogs
                .Include(c => c.Certificate)
                .FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<IEnumerable<CertificateDownloadLog>> GetByUserIdAsync(Guid userId)
        {
            return await _context.CertificateDownloadLogs
                .Include(c => c.Certificate)
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.DownloadDate)
                .ToListAsync();
        }

        public async Task<IEnumerable<CertificateDownloadLog>> GetByCertificateIdAsync(int certificateId)
        {
            return await _context.CertificateDownloadLogs
                .Include(c => c.Certificate)
                .Where(c => c.CertificateId == certificateId)
                .OrderByDescending(c => c.DownloadDate)
                .ToListAsync();
        }

        public async Task<CertificateDownloadLog> AddAsync(CertificateDownloadLog log)
        {
            _context.CertificateDownloadLogs.Add(log);
            await _context.SaveChangesAsync();
            return log;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var log = await _context.CertificateDownloadLogs.FindAsync(id);
            if (log == null) return false;

            _context.CertificateDownloadLogs.Remove(log);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}