using System.Collections.Generic;
using System.Threading.Tasks;
using HRMS.Entity.Models;

namespace HRMS.Services.Interfaces
{
    public interface ICertificateDownloadLogRepository
    {
        Task<IEnumerable<CertificateDownloadLog>> GetAllAsync();
        Task<CertificateDownloadLog?> GetByIdAsync(int id);
        Task<IEnumerable<CertificateDownloadLog>> GetByUserIdAsync(Guid userId);
        Task<IEnumerable<CertificateDownloadLog>> GetByCertificateIdAsync(int certificateId);
        Task<CertificateDownloadLog> AddAsync(CertificateDownloadLog log);
        Task<bool> DeleteAsync(int id);
    }
}