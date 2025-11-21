using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface IIdProofRepository
    {
        Task<Result<IEnumerable<IdProof>>> GetAllAsync();
        Task<Result<IdProof>> AddAsync(IdProof proof);
        Task<Result<IdProof>> GetByIdAsync(int id);
        Task<Result<IEnumerable<IdProof>>> GetByUserAsync(Guid userId);
        Task<Result<IdProof>> UpdateAsync(IdProof proof);
        Task<Result<bool>> DeleteAsync(int id);
        Task<Result<IdProof>> VerifyAsync(int id, Guid userId, Guid adminId, string? verifierName);
        Task<Result<int>> GetUserIdProofCountAsync(Guid userId);
        Task<Result<IdProof>> GetByUserAndDocumentTypeAsync(Guid userId, string documentType);
        Task<Result<bool>> DocumentNumberExistsAsync(string documentNumber, int? excludeId = null);
        Task<Result<bool>> DocumentNumberExistsGloballyAsync(string documentNumber, int? excludeId = null);
        Task<Result<bool>> ValidateImageDuplicationGloballyAsync(IFormFile file, int? excludeId = null);
        
        // Business Logic and Validation Methods
        Result<bool> ValidateDocumentType(string documentType);
        Result<bool> ValidateDocumentNumber(string documentType, string documentNumber);
        Result<bool> ValidateFile(IFormFile file);
        Task<Result<bool>> ValidateCreateBusinessRulesAsync(Guid userId, string documentType, string documentNumber, IFormFile file = null);
        Task<Result<bool>> ValidateUpdateBusinessRulesAsync(int id, Guid userId, string documentType, string documentNumber, IFormFile file = null);
        Result<string> GetNormalizedDocumentType(string documentType);
        Task<Result<object>> GetAvailableDocumentTypesAsync(Guid userId);
        Task<Result<object>> GetUserStatsAsync(Guid userId);
    }
}