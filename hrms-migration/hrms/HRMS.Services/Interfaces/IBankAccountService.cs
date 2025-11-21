using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using HRMS.Entity.DTO.BankAccountDTO;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Services.Interfaces
{
    public interface IBankAccountService
    {
        Task<Result<IEnumerable<BankAccountDto>>> GetByUserAsync(Guid userId, CancellationToken cancellationToken = default);
        Task<Result<BankAccountDto?>> GetByIdAsync(int id, CancellationToken cancellationToken = default);

        Task<Result<BankAccountDto>> CreateAsync(BankAccountCreateDto dto, CancellationToken cancellationToken = default);
        Task<Result<BankAccountDto?>> UpdateAsync(int id, BankAccountUpdateDto dto, CancellationToken cancellationToken = default);
        Task<Result<bool>> DeleteAsync(int id, CancellationToken cancellationToken = default);
    }
}

