using HRMS.Entity.DTO.BankAccountDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HRMS.Services.Repositories
{
    public class BankAccountService : IBankAccountService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<BankAccountService> _logger;
        private readonly IGenericUserClientRepository _userClient;

        public BankAccountService(ApplicationDbContext context, ILogger<BankAccountService> logger, IGenericUserClientRepository userClient)
        {
            _context = context;
            _logger = logger;
            _userClient = userClient;
        }

        private static (bool IsValid, string ErrorMessage) ValidateBankAccount(BankAccountCreateDto dto)
        {
            string accNum = dto.AccountNumber?.Replace(" ", "") ?? "";
            string ifsc = dto.IfscCode?.Replace(" ", "") ?? "";
            string esi = dto.EsiNumber?.Replace(" ", "") ?? "";
            string pf = dto.PfNumber?.Replace(" ", "") ?? "";

            if (string.IsNullOrWhiteSpace(dto.AccountHolderName) ||
                string.IsNullOrWhiteSpace(accNum) ||
                string.IsNullOrWhiteSpace(dto.BankName) ||
                string.IsNullOrWhiteSpace(dto.BranchName) ||
                string.IsNullOrWhiteSpace(ifsc))
            {
                return (false, "All fields except ESI Number and PF Number are mandatory.");
            }

            if (accNum.Length < 9 || accNum.Length > 18 || !accNum.All(char.IsDigit))
                return (false, "AccountNumber must be 9–18 digits.");

            if (ifsc.Length < 5 || ifsc.Length > 11 || !ifsc.All(char.IsLetterOrDigit))
                return (false, "IfscCode must be 5–11 alphanumeric characters.");

            if (!string.IsNullOrEmpty(esi) &&
                (esi.Length < 10 || esi.Length > 17 || !esi.All(char.IsDigit)))
                return (false, "ESI Number must be 10–17 digits if provided.");

            if (!string.IsNullOrEmpty(pf) && pf.Length != 12)
                return (false, "PfNumber must be exactly 12 characters if provided.");

            return (true, "");
        }
        

        public async Task<Result<IEnumerable<BankAccountDto>>> GetByUserAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Retrieving bank accounts for user {UserId}", userId);

            var userExistsResult = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{userId}");

            if (!userExistsResult.Success || !userExistsResult.Data)
            {
                _logger.LogWarning("User not found for ID {UserId}", userId);
                return new Result<IEnumerable<BankAccountDto>>
                {
                    Success = false,
                    Message = "User not found",
                    StatusCode = "404",
                    Errors = userExistsResult.Errors ?? new List<Errors> { new() { ErrorMessage = "User does not exist" } }
                };
            }

            try
            {
                var list = await _context.BankAccounts
                    .AsNoTracking()
                    .Where(x => x.UserId == userId)
                    .OrderByDescending(x => x.Id)
                    .ToListAsync(cancellationToken);

                var result = list.Select(x => Map(x)).ToList();

                _logger.LogInformation("Successfully retrieved {Count} bank accounts for user {UserId}", list.Count, userId);
                return new Result<IEnumerable<BankAccountDto>>
                {
                    Success = true,
                    Data = result,
                    Message = "Bank accounts retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving bank accounts for user {UserId}", userId);
                return new Result<IEnumerable<BankAccountDto>>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to retrieve bank accounts",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        public async Task<Result<BankAccountDto?>> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Retrieving bank account with ID {BankAccountId}", id);

            try
            {
                var e = await _context.BankAccounts
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

                if (e == null)
                {
                    _logger.LogWarning("Bank account with ID {BankAccountId} not found", id);
                    return new Result<BankAccountDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Bank account not found",
                        StatusCode = "404"
                    };
                }

                _logger.LogInformation("Successfully retrieved bank account with ID {BankAccountId}", id);
                return new Result<BankAccountDto?>
                {
                    Success = true,
                    Data = Map(e),
                    Message = "Bank account retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving bank account with ID {BankAccountId}", id);
                return new Result<BankAccountDto?>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to retrieve bank account",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<BankAccountDto>> CreateAsync(BankAccountCreateDto dto, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Creating bank account for user {UserId}", dto.UserId);

            // Validation
            var validation = ValidateBankAccount(dto);
            if (!validation.IsValid)
            {
                _logger.LogWarning("Bank account validation failed: {Message}", validation.ErrorMessage);
                return new Result<BankAccountDto>
                {
                    Success = false,
                    Message = validation.ErrorMessage,
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = validation.ErrorMessage } }
                };
            }

            // Check if user exists
            var userExistsResult = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{dto.UserId}");
            if (!userExistsResult.Success || !userExistsResult.Data)
            {
                _logger.LogWarning("User not found for ID {UserId}", dto.UserId);
                return new Result<BankAccountDto>
                {
                    Success = false,
                    Message = "User not found",
                    StatusCode = "404",
                    Errors = userExistsResult.Errors ?? new List<Errors> { new() { ErrorMessage = "User does not exist" } }
                };
            }

            try
            {
                // Check duplicate account number globally (across all users)
                var duplicateAccount = await _context.BankAccounts
                    .AsNoTracking()
                    .AnyAsync(x => x.AccountNumber == dto.AccountNumber.Replace(" ", ""), cancellationToken);

                if (duplicateAccount)
                {
                    _logger.LogWarning("Bank account creation failed: Account number {AccountNumber} already exists", dto.AccountNumber);
                    return new Result<BankAccountDto>
                    {
                        Success = false,
                        Message = "Account number already exists",
                        StatusCode = "409",
                        Errors = new List<Errors> { new() { ErrorMessage = "An account with this number already exists" } }
                    };
                }

                var entity = new BankAccount
                {
                    UserId = dto.UserId,
                    AccountHolderName = dto.AccountHolderName,
                    AccountNumber = dto.AccountNumber?.Replace(" ", ""),
                    BankName = dto.BankName,
                    BranchName = dto.BranchName,
                    IfscCode = dto.IfscCode?.Replace(" ", ""),
                    City = dto.City,
                    EsiNumber = dto.EsiNumber?.Replace(" ", ""),
                    PfNumber = dto.PfNumber?.Replace(" ", "")
                };

                _context.BankAccounts.Add(entity);
                await _context.SaveChangesAsync(cancellationToken);

                entity = await _context.BankAccounts.FirstAsync(x => x.Id == entity.Id, cancellationToken);

                _logger.LogInformation("Successfully created bank account with ID {BankAccountId} for user {UserId}", entity.Id, dto.UserId);
                return new Result<BankAccountDto>
                {
                    Success = true,
                    Data = Map(entity),
                    Message = "Bank account created successfully",
                    StatusCode = "201"
                };
            }
            catch (DbUpdateException ex) when (ex.InnerException?.Message?.Contains("IX_BankAccounts_AccountNumber_Unique") == true || 
                                              ex.InnerException?.Message?.Contains("duplicate") == true)
            {
                _logger.LogWarning(ex, "Database constraint violation: Account number {AccountNumber} already exists", dto.AccountNumber);
                return new Result<BankAccountDto>
                {
                    Success = false,
                    Message = "Account number already exists in the system",
                    StatusCode = "409",
                    Errors = new List<Errors> { new() { ErrorMessage = "An account with this number already exists in the system" } }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating bank account for user {UserId}", dto.UserId);
                return new Result<BankAccountDto>
                {
                    Success = false,
                    Message = "Failed to create bank account",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<BankAccountDto?>> UpdateAsync(int id, BankAccountUpdateDto dto, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Updating bank account with ID {BankAccountId}", id);

            // Validation
            var validation = ValidateBankAccount(new BankAccountCreateDto
            {
                UserId = dto.UserId,
                AccountHolderName = dto.AccountHolderName,
                AccountNumber = dto.AccountNumber,
                BankName = dto.BankName,
                BranchName = dto.BranchName,
                IfscCode = dto.IfscCode,
                City = dto.City,
                EsiNumber = dto.EsiNumber,
                PfNumber = dto.PfNumber
            });

            if (!validation.IsValid)
            {
                _logger.LogWarning("Bank account validation failed on update: {Message}", validation.ErrorMessage);
                return new Result<BankAccountDto?>
                {
                    Success = false,
                    Data = null,
                    Message = validation.ErrorMessage,
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = validation.ErrorMessage } }
                };
            }

            try
            {
                var e = await _context.BankAccounts.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

                if (e is null)
                {
                    _logger.LogWarning("Bank account with ID {BankAccountId} not found for update", id);
                    return new Result<BankAccountDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Bank account not found",
                        StatusCode = "404"
                    };
                }

                // Check for duplicate account number (exclude current record being updated)
                var normalizedAccountNumber = dto.AccountNumber?.Replace(" ", "") ?? "";
                var duplicateAccount = await _context.BankAccounts
                    .AsNoTracking()
                    .AnyAsync(x => x.AccountNumber == normalizedAccountNumber && x.Id != id, cancellationToken);

                if (duplicateAccount)
                {
                    _logger.LogWarning("Bank account update failed: Account number {AccountNumber} already exists for a different account", dto.AccountNumber);
                    return new Result<BankAccountDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Account number already exists for a different account",
                        StatusCode = "409",
                        Errors = new List<Errors> { new() { ErrorMessage = "An account with this number already exists for a different account" } }
                    };
                }

                e.AccountHolderName = dto.AccountHolderName;
                e.AccountNumber = dto.AccountNumber?.Replace(" ", "");
                e.BankName = dto.BankName;
                e.BranchName = dto.BranchName;
                e.IfscCode = dto.IfscCode?.Replace(" ", "");
                e.City = dto.City;
                e.EsiNumber = dto.EsiNumber?.Replace(" ", "");
                e.PfNumber = dto.PfNumber?.Replace(" ", "");

                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Successfully updated bank account with ID {BankAccountId}", id);
                return new Result<BankAccountDto?>
                {
                    Success = true,
                    Data = Map(e),
                    Message = "Bank account updated successfully",
                    StatusCode = "200"
                };
            }
            catch (DbUpdateException ex) when (ex.InnerException?.Message?.Contains("IX_BankAccounts_AccountNumber_Unique") == true || 
                                              ex.InnerException?.Message?.Contains("duplicate") == true)
            {
                _logger.LogWarning(ex, "Database constraint violation during update: Account number {AccountNumber} already exists", dto.AccountNumber);
                return new Result<BankAccountDto?>
                {
                    Success = false,
                    Data = null,
                    Message = "Account number already exists in the system",
                    StatusCode = "409",
                    Errors = new List<Errors> { new() { ErrorMessage = "An account with this number already exists in the system" } }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating bank account with ID {BankAccountId}", id);
                return new Result<BankAccountDto?>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to update bank account",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // Mapping helper
        private BankAccountDto Map(BankAccount e) => new BankAccountDto
        {
            Id = e.Id,
            UserId = e.UserId,
            AccountHolderName = e.AccountHolderName,
            AccountNumber = e.AccountNumber,
            BankName = e.BankName,
            BranchName = e.BranchName,
            IfscCode = e.IfscCode,
            City = e.City,
            EsiNumber = e.EsiNumber,
            PfNumber = e.PfNumber
        };
        public async Task<Result<bool>> DeleteAsync(int id, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Deleting bank account with ID {BankAccountId}", id);

            try
            {
                var e = await _context.BankAccounts.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
                if (e is null)
                {
                    _logger.LogWarning("Bank account with ID {BankAccountId} not found for deletion", id);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Bank account not found",
                        StatusCode = "404"
                    };
                }

                _context.BankAccounts.Remove(e);
                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Successfully deleted bank account with ID {BankAccountId}", id);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Bank account deleted successfully",
                    StatusCode = "200"
                };
            }
            catch (DbUpdateException ex) when (ex.InnerException?.Message?.Contains("REFERENCE constraint") == true)
            {
                _logger.LogWarning(ex, "Cannot delete bank account with ID {BankAccountId} due to foreign key constraint", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Cannot delete bank account as it is referenced by other records",
                    StatusCode = "409",
                    Errors = new List<Errors> { new() { ErrorMessage = "Bank account is in use and cannot be deleted" } }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting bank account with ID {BankAccountId}", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to delete bank account",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

    }
}

