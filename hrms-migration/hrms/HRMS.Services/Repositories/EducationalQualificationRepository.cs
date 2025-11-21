using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using HRMS.Services.Common.Constant;
using HRMS.Services.Common.Behaviors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using HRMS.Entity.Common.Enum;

namespace HRMS.Services.Repositories
{
    public class EducationalQualificationRepository : IEducationalQualificationRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<EducationalQualificationRepository> _logger;

        // Business rules constants
        private const int MaxQualificationsPerUser = 10;
        private const int MinDegreeLength = 2;
        private const int MaxDegreeLength = 100;
        private const int MinSpecializationLength = 1;
        private const int MaxSpecializationLength = 100;
        private const int MinInstitutionLength = 2;
        private const int MaxInstitutionLength = 200;
        private const int MaxEducationHistoryYears = 70;
        private const decimal MinPercentage = 0;
        private const decimal MaxPercentage = 100;

        public EducationalQualificationRepository(ApplicationDbContext context, IGenericUserClientRepository userClient, ILogger<EducationalQualificationRepository> logger)
        {
            _context = context;
            _userClient = userClient ?? throw new ArgumentNullException(nameof(userClient));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<Result<IEnumerable<EducationalQualificationDto>>> GetAllAsync(
    CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Retrieving ALL educational qualifications with verification flag");

            try
            {
                // Step 1: latest VerifiedDate per user for "Education"
                var latestEducationDates =
                    from v in _context.VerificationStatuses.AsNoTracking()
                    where v.FieldName == "Education"
                    group v by v.UserId into g
                    select new
                    {
                        UserId = g.Key,
                        VerifiedDate = g.Max(x => x.VerifiedDate) // nullable DateTime?
                    };

                // Step 2: left join quals -> latest date -> verification row
                var query =
                    from q in _context.EducationalQualifications.AsNoTracking()
                    join ld in latestEducationDates
                        on q.UserId equals ld.UserId into ldj
                    from ld in ldj.DefaultIfEmpty()
                    join v in _context.VerificationStatuses.AsNoTracking()
                        on new { q.UserId, VerifiedDate = ld.VerifiedDate }
                        equals new { v.UserId, v.VerifiedDate } into vj
                    from v in vj.DefaultIfEmpty()
                    orderby q.UserId, q.CompletionDate descending
                    select new EducationalQualificationDto
                    {
                        Id = q.Id,
                        UserId = q.UserId,
                        Qualification = q.Qualification,
                        Specialization = q.Specialization,
                        Institution = q.Institution,
                        CompletionDate = q.CompletionDate,
                        Percentage = q.Percentage,
                        IsVerified = v != null && v.IsVerified,
                        VerifiedDate = v != null ? v.VerifiedDate : null,
                        VerifiedByAdminId = v != null ? v.VerifiedByAdminId : null
                    };

                var data = await query.ToListAsync(cancellationToken);

                return new Result<IEnumerable<EducationalQualificationDto>>
                {
                    Success = true,
                    Data = data,
                    Message = "All educational qualifications retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving ALL educational qualifications");
                return new Result<IEnumerable<EducationalQualificationDto>>
                {
                    Success = false,
                    Message = "Failed to retrieve educational qualifications",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        // --------- EXISTING: Per-user version with verification ----------
        public async Task<Result<IEnumerable<EducationalQualificationDto>>> GetByUserIdAsync(
            Guid userId, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Retrieving educational qualifications (with verification). UserId: {UserId}", userId);

            try
            {
                var qualifications = await _context.EducationalQualifications
                    .AsNoTracking()
                    .Where(q => q.UserId == userId)
                    .OrderByDescending(q => q.CompletionDate)
                    .ToListAsync(cancellationToken);

                // get latest education verification for this user
                var v = await _context.VerificationStatuses
                    .AsNoTracking()
                    .Where(x => x.UserId == userId && x.FieldName == "Education")
                    .OrderByDescending(x => x.VerifiedDate)
                    .FirstOrDefaultAsync(cancellationToken);

                var data = qualifications.Select(q => new EducationalQualificationDto
                {
                    Id = q.Id,
                    UserId = q.UserId,
                    Qualification = q.Qualification,
                    Specialization = q.Specialization,
                    Institution = q.Institution,
                    CompletionDate = q.CompletionDate,
                    Percentage = q.Percentage,
                    IsVerified = v != null && v.IsVerified,
                    VerifiedDate = v?.VerifiedDate,
                    VerifiedByAdminId = v?.VerifiedByAdminId
                }).ToList();

                return new Result<IEnumerable<EducationalQualificationDto>>
                {
                    Success = true,
                    Data = data,
                    Message = "User educational qualifications retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving educational qualifications. UserId: {UserId}", userId);
                return new Result<IEnumerable<EducationalQualificationDto>>
                {
                    Success = false,
                    Message = "Failed to retrieve user educational qualifications",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<EducationalQualification?>> GetByIdAsync(int id)
        {
            _logger.LogInformation("Retrieving educational qualification by ID. QualificationId: {QualificationId}", id);

            try
            {
                var qualification = await _context.EducationalQualifications.FindAsync(id);
                
                if (qualification == null)
                {
                    _logger.LogWarning("Educational qualification not found. QualificationId: {QualificationId}", id);
                    return new Result<EducationalQualification?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Educational qualification not found",
                        StatusCode = "404"
                    };
                }

                _logger.LogInformation("Educational qualification retrieved successfully. QualificationId: {QualificationId}, UserId: {UserId}, Degree: {Degree}, Institution: {Institution}", 
                    id, qualification.UserId, qualification.Qualification, qualification.Institution);

                return new Result<EducationalQualification?>
                {
                    Success = true,
                    Data = qualification,
                    Message = "Educational qualification retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving educational qualification. QualificationId: {QualificationId}", id);
                return new Result<EducationalQualification?>
                {
                    Success = false,
                    Message = "Failed to retrieve educational qualification",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<bool>> DeleteAsync(int id)
        {
            _logger.LogInformation("Deleting educational qualification. QualificationId: {QualificationId}", id);

            try
            {
                var existing = await _context.EducationalQualifications.FindAsync(id);
                if (existing == null)
                {
                    _logger.LogWarning("Educational qualification not found for deletion. QualificationId: {QualificationId}", id);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Educational qualification not found",
                        StatusCode = "404"
                    };
                }

                _logger.LogDebug("Removing educational qualification from database. QualificationId: {QualificationId}, UserId: {UserId}, Degree: {Degree}, Institution: {Institution}", 
                    id, existing.UserId, existing.Qualification, existing.Institution);

                _context.EducationalQualifications.Remove(existing);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Educational qualification deleted successfully. QualificationId: {QualificationId}, UserId: {UserId}", 
                    id, existing.UserId);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Educational qualification deleted successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting educational qualification. QualificationId: {QualificationId}", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to delete educational qualification",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<bool>> ValidateUserExistsAsync(Guid userId)
        {
            _logger.LogDebug("Validating user existence. UserId: {UserId}", userId);

            if (userId == Guid.Empty)
            {
                _logger.LogDebug("Invalid userId format (empty GUID). UserId: {UserId}", userId);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Invalid userId format",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "UserId cannot be empty" } }
                };
            }

            try
            {
                var result = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{userId}");
                if (!result.Success || !result.Data)
                {
                    _logger.LogDebug("User does not exist. UserId: {UserId}", userId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Invalid userId. The specified user does not exist",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "User not found" } }
                    };
                }

                _logger.LogDebug("User validation successful. UserId: {UserId}", userId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "User validation successful",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating user existence. UserId: {UserId}", userId);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Unable to validate userId due to system error",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // Helper validation methods
        private Result<bool> ValidateDegree(QualificationType qualification)
        {
            _logger.LogDebug("Validating degree. Degree: {Degree}", qualification);

            if (!Enum.IsDefined(typeof(QualificationType), qualification))
            {
                _logger.LogWarning("Degree validation failed - invalid enum value: {Value}", (int)qualification);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Invalid degree value",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Unknown degree option" } }
                };
            }

    
            //if (qualification is QualificationType.None)
            //{
            //    _logger.LogWarning("Degree validation failed - placeholder value: {qualification}", qualification);
            //    return new Result<bool>
            //    {
            //        Success = false,
            //        Data = false,
            //        Message = "Degree is required",
            //        StatusCode = "400",
            //        Errors = new List<Errors> { new() { ErrorMessage = "Degree field cannot be empty" } }
            //    };
            //}


            var name = qualification.ToString();
            var trimmed = name.Trim();

            if (trimmed.Length < MinDegreeLength)
            {
                _logger.LogWarning("Degree validation failed - too short. Degree: {Degree}, Length: {Length}, MinLength: {MinLength}",
                    trimmed, trimmed.Length, MinDegreeLength);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Degree must be at least {MinDegreeLength} characters long",
                    StatusCode = "400"
                };
            }

            if (!Regex.IsMatch(trimmed, @"^[A-Za-z\s\.\-&()]+$"))
            {
                _logger.LogWarning("Degree validation failed - invalid format. Degree: {Degree}", trimmed);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Degree can only contain letters, spaces, periods, hyphens, ampersands, and parentheses",
                    StatusCode = "400"
                };
            }

            _logger.LogDebug("Degree validation passed. Degree: {Degree}", trimmed);
            return new Result<bool>
            {
                Success = true,
                Data = true,
                Message = "Degree validation successful",
                StatusCode = "200"
            };
        }

        private Result<bool> ValidateSpecialization(string specialization)
        {
            _logger.LogDebug("Validating specialization. Specialization: {Specialization}", specialization);

            if (string.IsNullOrWhiteSpace(specialization))
            {
                _logger.LogWarning("Specialization validation failed - null or empty");
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Specialization is required",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Specialization field cannot be empty" } }
                };
            }

            var trimmedSpecialization = specialization.Trim();
            
            if (trimmedSpecialization.Length < MinSpecializationLength)
            {
                _logger.LogWarning("Specialization validation failed - too short. Specialization: {Specialization}, Length: {Length}, MinLength: {MinLength}", 
                    specialization, trimmedSpecialization.Length, MinSpecializationLength);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Specialization must be at least {MinSpecializationLength} character long",
                    StatusCode = "400"
                };
            }

            if (trimmedSpecialization.Length > MaxSpecializationLength)
            {
                _logger.LogWarning("Specialization validation failed - too long. Specialization: {Specialization}, Length: {Length}, MaxLength: {MaxLength}", 
                    specialization, trimmedSpecialization.Length, MaxSpecializationLength);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Specialization cannot exceed {MaxSpecializationLength} characters",
                    StatusCode = "400"
                };
            }

            if (!Regex.IsMatch(trimmedSpecialization, @"^[A-Za-z\s\.\-&(),']+$"))
            {
                _logger.LogWarning("Specialization validation failed - invalid format. Specialization: {Specialization}", specialization);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Specialization can only contain letters, spaces, hyphens, ampersands, and parentheses",
                    StatusCode = "400"
                };
            }

            _logger.LogDebug("Specialization validation passed. Specialization: {Specialization}", specialization);
            return new Result<bool>
            {
                Success = true,
                Data = true,
                Message = "Specialization validation successful",
                StatusCode = "200"
            };
        }

        private Result<bool> ValidateInstitution(string institution)
        {
            _logger.LogDebug("Validating institution. Institution: {Institution}", institution);

            if (string.IsNullOrWhiteSpace(institution))
            {
                _logger.LogWarning("Institution validation failed - null or empty");
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Institution is required",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Institution field cannot be empty" } }
                };
            }

            var trimmedInstitution = institution.Trim();
            
            if (trimmedInstitution.Length < MinInstitutionLength)
            {
                _logger.LogWarning("Institution validation failed - too short. Institution: {Institution}, Length: {Length}, MinLength: {MinLength}", 
                    institution, trimmedInstitution.Length, MinInstitutionLength);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Institution must be at least {MinInstitutionLength} characters long",
                    StatusCode = "400"
                };
            }

            if (trimmedInstitution.Length > MaxInstitutionLength)
            {
                _logger.LogWarning("Institution validation failed - too long. Institution: {Institution}, Length: {Length}, MaxLength: {MaxLength}", 
                    institution, trimmedInstitution.Length, MaxInstitutionLength);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Institution cannot exceed {MaxInstitutionLength} characters",
                    StatusCode = "400"
                };
            }

            if (!Regex.IsMatch(trimmedInstitution, @"^[A-Za-z\s\.\-&(),']+$"))
            {
                _logger.LogWarning("Institution validation failed - invalid format. Institution: {Institution}", institution);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Institution can only contain letters, numbers, spaces, periods, hyphens, ampersands, commas, and parentheses",
                    StatusCode = "400"
                };
            }

            _logger.LogDebug("Institution validation passed. Institution: {Institution}", institution);
            return new Result<bool>
            {
                Success = true,
                Data = true,
                Message = "Institution validation successful",
                StatusCode = "200"
            };
        }

        private Result<bool> ValidateCompletionDate(DateOnly? completionDate)
        {
            _logger.LogDebug("Validating completion date. CompletionDate: {CompletionDate}", completionDate);

            if (!completionDate.HasValue)
            {
                _logger.LogDebug("Completion date is optional, validation passed");
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Completion date validation successful (optional field)",
                    StatusCode = "200"
                };
            }

            var today = DateOnly.FromDateTime(DateTime.Today);
            var minDate = today.AddYears(-MaxEducationHistoryYears);

            if (completionDate.Value < minDate)
            {
                _logger.LogWarning("Completion date validation failed - too old. CompletionDate: {CompletionDate}, MinDate: {MinDate}, MaxHistoryYears: {MaxHistoryYears}", 
                    completionDate.Value, minDate, MaxEducationHistoryYears);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Completion date cannot be older than {MaxEducationHistoryYears} years from today",
                    StatusCode = "400"
                };
            }

            if (completionDate.Value >= today)
            {
                _logger.LogWarning("Completion date validation failed - current or future date. CompletionDate: {CompletionDate}, Today: {Today}", 
                    completionDate.Value, today);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Completion date must be a past date, not today or in the future",
                    StatusCode = "400"
                };
            }

            _logger.LogDebug("Completion date validation passed. CompletionDate: {CompletionDate}", completionDate.Value);
            return new Result<bool>
            {
                Success = true,
                Data = true,
                Message = "Completion date validation successful",
                StatusCode = "200"
            };
        }

        private Result<bool> ValidatePercentage(decimal? percentage)
        {
            _logger.LogDebug("Validating percentage. Percentage: {Percentage}", percentage);

            if (!percentage.HasValue)
            {
                _logger.LogDebug("Percentage is optional, validation passed");
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Percentage validation successful (optional field)",
                    StatusCode = "200"
                };
            }

            if (percentage.Value < MinPercentage || percentage.Value > MaxPercentage)
            {
                _logger.LogWarning("Percentage validation failed - out of range. Percentage: {Percentage}, MinPercentage: {MinPercentage}, MaxPercentage: {MaxPercentage}", 
                    percentage.Value, MinPercentage, MaxPercentage);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Percentage must be between {MinPercentage} and {MaxPercentage}",
                    StatusCode = "400"
                };
            }

            _logger.LogDebug("Percentage validation passed. Percentage: {Percentage}", percentage.Value);
            return new Result<bool>
            {
                Success = true,
                Data = true,
                Message = "Percentage validation successful",
                StatusCode = "200"
            };
        }

        private async Task<Result<bool>> ValidateBusinessRulesForCreateAsync(Guid userId, QualificationType qualification, string specialization, string institution)
        {
            _logger.LogDebug("Validating business rules for create. UserId: {UserId}, Degree: {Degree}, Specialization: {Specialization}, Institution: {Institution}", 
                userId, qualification, specialization, institution);

            try
            {
                var existingQualificationsResult = await GetByUserIdAsync(userId);
                if (!existingQualificationsResult.Success)
                {
                    _logger.LogWarning("Failed to retrieve existing qualifications for business rules validation. UserId: {UserId}, Error: {Error}", 
                        userId, existingQualificationsResult.Message);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = existingQualificationsResult.Message,
                        StatusCode = existingQualificationsResult.StatusCode,
                        Errors = existingQualificationsResult.Errors
                    };
                }

                var existingQualifications = existingQualificationsResult.Data;

                _logger.LogDebug("Business rules validation - current stats. UserId: {UserId}, ExistingCount: {ExistingCount}, MaxAllowed: {MaxAllowed}", 
                    userId, existingQualifications.Count(), MaxQualificationsPerUser);

                // Check maximum qualifications limit
                if (existingQualifications.Count() >= MaxQualificationsPerUser)
                {
                    _logger.LogWarning("Maximum qualifications limit exceeded. UserId: {UserId}, CurrentCount: {CurrentCount}, MaxAllowed: {MaxAllowed}", 
                        userId, existingQualifications.Count(), MaxQualificationsPerUser);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"Maximum educational qualifications limit ({MaxQualificationsPerUser}) reached for this user",
                        StatusCode = "400"
                    };
                }

                // Check for duplicates
                var duplicateExists = existingQualifications.Any(e =>
                    e.Qualification == qualification &&
                    e.Specialization.Equals(specialization, StringComparison.OrdinalIgnoreCase) &&
                    e.Institution.Equals(institution, StringComparison.OrdinalIgnoreCase));

                if (duplicateExists)
                {
                    _logger.LogWarning("Duplicate educational qualification found. UserId: {UserId}, Degree: {Degree}, Specialization: {Specialization}, Institution: {Institution}", 
                        userId, qualification, specialization, institution);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Duplicate educational record for this user",
                        StatusCode = "400"
                    };
                }

                _logger.LogDebug("Business rules validation passed for create. UserId: {UserId}", userId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Business rules validation successful",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating business rules for create. UserId: {UserId}, Degree: {Degree}", userId, qualification);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to validate business rules",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        private async Task<Result<bool>> ValidateBusinessRulesForUpdateAsync(int id, Guid userId, QualificationType qualification, string specialization, string institution)
        {
            _logger.LogDebug("Validating business rules for update. QualificationId: {QualificationId}, UserId: {UserId}, Degree: {Degree}, Specialization: {Specialization}, Institution: {Institution}", 
                id, userId, qualification, specialization, institution);

            try
            {
                var existingQualificationsResult = await GetByUserIdAsync(userId);
                if (!existingQualificationsResult.Success)
                {
                    _logger.LogWarning("Failed to retrieve existing qualifications for update business rules validation. QualificationId: {QualificationId}, UserId: {UserId}, Error: {Error}", 
                        id, userId, existingQualificationsResult.Message);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = existingQualificationsResult.Message,
                        StatusCode = existingQualificationsResult.StatusCode,
                        Errors = existingQualificationsResult.Errors
                    };
                }

                var existingQualifications = existingQualificationsResult.Data;

                // Check for duplicates (excluding current record)
                var duplicateExists = existingQualifications.Any(e =>
                    e.Id != id &&
                    e.Qualification == qualification &&
                    e.Specialization.Equals(specialization, StringComparison.OrdinalIgnoreCase) &&
                    e.Institution.Equals(institution, StringComparison.OrdinalIgnoreCase));

                if (duplicateExists)
                {
                    _logger.LogWarning("Duplicate educational qualification found in update. QualificationId: {QualificationId}, UserId: {UserId}, Degree: {Degree}, Specialization: {Specialization}, Institution: {Institution}", 
                        id, userId, qualification, specialization, institution);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Another educational record with the same details already exists for this user",
                        StatusCode = "400"
                    };
                }

                _logger.LogDebug("Business rules validation passed for update. QualificationId: {QualificationId}, UserId: {UserId}", id, userId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Business rules validation successful",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating business rules for update. QualificationId: {QualificationId}, UserId: {UserId}", id, userId);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to validate business rules",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<EducationalQualification>> CreateEducationalQualificationAsync(EducationalQualificationCreateDto dto)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting educational qualification creation. OperationId: {OperationId}, UserId: {UserId}, Degree: {Degree}, Specialization: {Specialization}, Institution: {Institution}", 
                operationId, dto.UserId, dto.Qualification, dto.Specialization, dto.Institution);

            try
            {
                // User existence validation
                _logger.LogDebug("Starting user validation. OperationId: {OperationId}", operationId);
                var userValidation = await ValidateUserExistsAsync(dto.UserId);
                if (!userValidation.Success)
                {
                    _logger.LogWarning("User validation failed in create. OperationId: {OperationId}, UserId: {UserId}, Error: {Error}", 
                        operationId, dto.UserId, userValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = userValidation.Message,
                        StatusCode = userValidation.StatusCode,
                        Errors = userValidation.Errors
                    };
                }

                // Field validations
                _logger.LogDebug("Starting field validations. OperationId: {OperationId}", operationId);
                var degreeValidation = ValidateDegree(dto.Qualification);
                if (!degreeValidation.Success)
                {
                    _logger.LogWarning("Degree validation failed in create. OperationId: {OperationId}, Degree: {Degree}, Error: {Error}", 
                        operationId, dto.Qualification, degreeValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = degreeValidation.Message,
                        StatusCode = degreeValidation.StatusCode,
                        Errors = degreeValidation.Errors
                    };
                }

                var specializationValidation = ValidateSpecialization(dto.Specialization);
                if (!specializationValidation.Success)
                {
                    _logger.LogWarning("Specialization validation failed in create. OperationId: {OperationId}, Specialization: {Specialization}, Error: {Error}", 
                        operationId, dto.Specialization, specializationValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = specializationValidation.Message,
                        StatusCode = specializationValidation.StatusCode,
                        Errors = specializationValidation.Errors
                    };
                }

                var institutionValidation = ValidateInstitution(dto.Institution);
                if (!institutionValidation.Success)
                {
                    _logger.LogWarning("Institution validation failed in create. OperationId: {OperationId}, Institution: {Institution}, Error: {Error}", 
                        operationId, dto.Institution, institutionValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = institutionValidation.Message,
                        StatusCode = institutionValidation.StatusCode,
                        Errors = institutionValidation.Errors
                    };
                }

                var dateValidation = ValidateCompletionDate(dto.CompletionDate);
                if (!dateValidation.Success)
                {
                    _logger.LogWarning("Completion date validation failed in create. OperationId: {OperationId}, CompletionDate: {CompletionDate}, Error: {Error}", 
                        operationId, dto.CompletionDate, dateValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = dateValidation.Message,
                        StatusCode = dateValidation.StatusCode,
                        Errors = dateValidation.Errors
                    };
                }

                var percentageValidation = ValidatePercentage(dto.Percentage);
                if (!percentageValidation.Success)
                {
                    _logger.LogWarning("Percentage validation failed in create. OperationId: {OperationId}, Percentage: {Percentage}, Error: {Error}", 
                        operationId, dto.Percentage, percentageValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = percentageValidation.Message,
                        StatusCode = percentageValidation.StatusCode,
                        Errors = percentageValidation.Errors
                    };
                }

                // Business rules validation
                _logger.LogDebug("Starting business rules validation. OperationId: {OperationId}", operationId);
                var businessRulesValidation = await ValidateBusinessRulesForCreateAsync(dto.UserId, dto.Qualification, dto.Specialization, dto.Institution);
                if (!businessRulesValidation.Success)
                {
                    _logger.LogWarning("Business rules validation failed in create. OperationId: {OperationId}, Error: {Error}", 
                        operationId, businessRulesValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = businessRulesValidation.Message,
                        StatusCode = businessRulesValidation.StatusCode,
                        Errors = businessRulesValidation.Errors
                    };
                }

                _logger.LogDebug("Creating educational qualification entity. OperationId: {OperationId}", operationId);
                var entity = new EducationalQualification
                {
                    Id = 0,
                    UserId = dto.UserId,
                    Qualification = dto.Qualification,
                    Specialization = dto.Specialization.Trim(),
                    Institution = dto.Institution.Trim(),
                    CompletionDate = dto.CompletionDate,
                    Percentage = dto.Percentage
                };

                await _context.EducationalQualifications.AddAsync(entity);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Educational qualification created successfully. OperationId: {OperationId}, QualificationId: {QualificationId}, UserId: {UserId}, Degree: {Degree}, Institution: {Institution}", 
                    operationId, entity.Id, dto.UserId, dto.Qualification, dto.Institution);

                return new Result<EducationalQualification>
                {
                    Success = true,
                    Data = entity,
                    Message = "Educational qualification created successfully",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating educational qualification. OperationId: {OperationId}, UserId: {UserId}, Degree: {Degree}", 
                    operationId, dto.UserId, dto.Qualification);
                return new Result<EducationalQualification>
                {
                    Success = false,
                    Message = "Failed to create educational qualification",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<EducationalQualification>> UpdateEducationalQualificationAsync(int id, EducationalQualificationCreateDto dto)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting educational qualification update. OperationId: {OperationId}, QualificationId: {QualificationId}, UserId: {UserId}, Degree: {Degree}, Specialization: {Specialization}, Institution: {Institution}", 
                operationId, id, dto.UserId, dto.Qualification, dto.Specialization, dto.Institution);

            try
            {
                var existingResult = await GetByIdAsync(id);
                if (!existingResult.Success || existingResult.Data == null)
                {
                    _logger.LogWarning("Educational qualification not found for update. OperationId: {OperationId}, QualificationId: {QualificationId}", 
                        operationId, id);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = "Educational qualification not found",
                        StatusCode = "404"
                    };
                }

                var existing = existingResult.Data;

                _logger.LogDebug("Updating educational qualification properties. OperationId: {OperationId}, QualificationId: {QualificationId}, OldDegree: {OldDegree}, NewDegree: {NewDegree}, OldInstitution: {OldInstitution}, NewInstitution: {NewInstitution}, OldUserId: {OldUserId}, NewUserId: {NewUserId}", 
                    operationId, id, existing.Qualification, dto.Qualification, existing.Institution, dto.Institution, existing.UserId, dto.UserId);

                // User existence validation (if UserId is being changed)
                if (existing.UserId != dto.UserId)
                {
                    _logger.LogDebug("UserId change detected, validating new user. OperationId: {OperationId}, QualificationId: {QualificationId}, OldUserId: {OldUserId}, NewUserId: {NewUserId}", 
                        operationId, id, existing.UserId, dto.UserId);
                    var userValidation = await ValidateUserExistsAsync(dto.UserId);
                    if (!userValidation.Success)
                    {
                        _logger.LogWarning("New user validation failed in update. OperationId: {OperationId}, QualificationId: {QualificationId}, NewUserId: {NewUserId}, Error: {Error}", 
                            operationId, id, dto.UserId, userValidation.Message);
                        return new Result<EducationalQualification>
                        {
                            Success = false,
                            Message = userValidation.Message,
                            StatusCode = userValidation.StatusCode,
                            Errors = userValidation.Errors
                        };
                    }
                }

                // Field validations
                var degreeValidation = ValidateDegree(dto.Qualification);
                if (!degreeValidation.Success)
                {
                    _logger.LogWarning("Degree validation failed in update. OperationId: {OperationId}, QualificationId: {QualificationId}, Degree: {Degree}, Error: {Error}", 
                        operationId, id, dto.Qualification, degreeValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = degreeValidation.Message,
                        StatusCode = degreeValidation.StatusCode,
                        Errors = degreeValidation.Errors
                    };
                }

                var specializationValidation = ValidateSpecialization(dto.Specialization);
                if (!specializationValidation.Success)
                {
                    _logger.LogWarning("Specialization validation failed in update. OperationId: {OperationId}, QualificationId: {QualificationId}, Specialization: {Specialization}, Error: {Error}", 
                        operationId, id, dto.Specialization, specializationValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = specializationValidation.Message,
                        StatusCode = specializationValidation.StatusCode,
                        Errors = specializationValidation.Errors
                    };
                }

                var institutionValidation = ValidateInstitution(dto.Institution);
                if (!institutionValidation.Success)
                {
                    _logger.LogWarning("Institution validation failed in update. OperationId: {OperationId}, QualificationId: {QualificationId}, Institution: {Institution}, Error: {Error}", 
                        operationId, id, dto.Institution, institutionValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = institutionValidation.Message,
                        StatusCode = institutionValidation.StatusCode,
                        Errors = institutionValidation.Errors
                    };
                }

                var dateValidation = ValidateCompletionDate(dto.CompletionDate);
                if (!dateValidation.Success)
                {
                    _logger.LogWarning("Completion date validation failed in update. OperationId: {OperationId}, QualificationId: {QualificationId}, CompletionDate: {CompletionDate}, Error: {Error}", 
                        operationId, id, dto.CompletionDate, dateValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = dateValidation.Message,
                        StatusCode = dateValidation.StatusCode,
                        Errors = dateValidation.Errors
                    };
                }

                var percentageValidation = ValidatePercentage(dto.Percentage);
                if (!percentageValidation.Success)
                {
                    _logger.LogWarning("Percentage validation failed in update. OperationId: {OperationId}, QualificationId: {QualificationId}, Percentage: {Percentage}, Error: {Error}", 
                        operationId, id, dto.Percentage, percentageValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = percentageValidation.Message,
                        StatusCode = percentageValidation.StatusCode,
                        Errors = percentageValidation.Errors
                    };
                }

                // Business rules validation
                var businessRulesValidation = await ValidateBusinessRulesForUpdateAsync(id, dto.UserId, dto.Qualification, dto.Specialization, dto.Institution);
                if (!businessRulesValidation.Success)
                {
                    _logger.LogWarning("Business rules validation failed in update. OperationId: {OperationId}, QualificationId: {QualificationId}, Error: {Error}", 
                        operationId, id, businessRulesValidation.Message);
                    return new Result<EducationalQualification>
                    {
                        Success = false,
                        Message = businessRulesValidation.Message,
                        StatusCode = businessRulesValidation.StatusCode,
                        Errors = businessRulesValidation.Errors
                    };
                }

                existing.UserId = dto.UserId;
                existing.Qualification = dto.Qualification;
                existing.Specialization = dto.Specialization.Trim();
                existing.Institution = dto.Institution.Trim();
                existing.CompletionDate = dto.CompletionDate;
                existing.Percentage = dto.Percentage;

                await _context.SaveChangesAsync();

                _logger.LogInformation("Educational qualification updated successfully. OperationId: {OperationId}, QualificationId: {QualificationId}, UserId: {UserId}, Degree: {Degree}, Institution: {Institution}", 
                    operationId, id, dto.UserId, dto.Qualification, dto.Institution);

                return new Result<EducationalQualification>
                {
                    Success = true,
                    Data = existing,
                    Message = "Educational qualification updated successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating educational qualification. OperationId: {OperationId}, QualificationId: {QualificationId}, UserId: {UserId}", 
                    operationId, id, dto.UserId);
                return new Result<EducationalQualification>
                {
                    Success = false,
                    Message = "Failed to update educational qualification",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<object>> GetUserStatsAsync(Guid userId)
        {
            _logger.LogInformation("Retrieving user statistics for educational qualifications. UserId: {UserId}", userId);

            try
            {
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.Success)
                {
                    _logger.LogWarning("User validation failed for stats. UserId: {UserId}, Error: {Error}", userId, userValidation.Message);
                    return new Result<object>
                    {
                        Success = false,
                        Message = userValidation.Message,
                        StatusCode = userValidation.StatusCode,
                        Errors = userValidation.Errors
                    };
                }

                var qualificationsResult = await GetByUserIdAsync(userId);
                if (!qualificationsResult.Success)
                {
                    _logger.LogWarning("Failed to retrieve qualifications for stats. UserId: {UserId}, Error: {Error}", userId, qualificationsResult.Message);
                    return new Result<object>
                    {
                        Success = false,
                        Message = qualificationsResult.Message,
                        StatusCode = qualificationsResult.StatusCode,
                        Errors = qualificationsResult.Errors
                    };
                }

                var qualifications = qualificationsResult.Data;

                var stats = new
                {
                    UserId = userId,
                    TotalQualifications = qualifications.Count(),
                    MaxQualifications = MaxQualificationsPerUser,
                    RemainingSlots = Math.Max(0, MaxQualificationsPerUser - qualifications.Count()),
                    CanAddMore = qualifications.Count() < MaxQualificationsPerUser,
                    QualificationsByDegree = qualifications
                        .GroupBy(q => q.Qualification)
                        .Select(g => new { Degree = g.Key, Count = g.Count() })
                        .ToList(),
                    LatestQualification = qualifications
                        .OrderByDescending(q => q.CompletionDate)
                        .Select(q => new { q.Qualification, q.Specialization, q.Institution, q.CompletionDate })
                        .FirstOrDefault(),
                    AveragePercentage = qualifications.Where(q => q.Percentage.HasValue).Any() 
                        ? qualifications.Where(q => q.Percentage.HasValue).Average(q => q.Percentage.Value)
                        : (decimal?)null
                };

                _logger.LogInformation("User statistics retrieved successfully. UserId: {UserId}, TotalQualifications: {TotalQualifications}, RemainingSlots: {RemainingSlots}, AveragePercentage: {AveragePercentage}", 
                    userId, stats.TotalQualifications, stats.RemainingSlots, stats.AveragePercentage);

                return new Result<object>
                {
                    Success = true,
                    Data = stats,
                    Message = "User statistics retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user statistics. UserId: {UserId}", userId);
                return new Result<object>
                {
                    Success = false,
                    Message = "Failed to retrieve user statistics",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public Result<object> GetValidationRules()
        {
            _logger.LogInformation("Retrieving validation rules");

            try
            {
                var rules = new
                {
                    UserValidation = new
                    {
                        Required = true,
                        Description = "UserId must reference an existing user in the system"
                    },
                    FieldLimits = new
                    {
                        MaxQualificationsPerUser = MaxQualificationsPerUser,
                        MinDegreeLength = MinDegreeLength,
                        MaxDegreeLength = MaxDegreeLength,
                        MinSpecializationLength = MinSpecializationLength,
                        MaxSpecializationLength = MaxSpecializationLength,
                        MinInstitutionLength = MinInstitutionLength,
                        MaxInstitutionLength = MaxInstitutionLength,
                        MaxEducationHistoryYears = MaxEducationHistoryYears,
                        MinPercentage = MinPercentage,
                        MaxPercentage = MaxPercentage
                    },
                    ValidationRules = new
                    {
                        RequiredFields = new[] { "Degree", "Specialization", "Institution" },
                        OptionalFields = new[] { "CompletionDate", "Percentage" },
                        DegreeFormat = "Letters, spaces, periods, hyphens, ampersands, and parentheses only",
                        SpecializationFormat = "Letters, spaces, hyphens, ampersands, and parentheses only",
                        InstitutionFormat = "Letters, numbers, spaces, periods, hyphens, ampersands, commas, and parentheses only",
                        CompletionDateRange = $"Cannot be older than {MaxEducationHistoryYears} years or in the future",
                        PercentageRange = $"Must be between {MinPercentage} and {MaxPercentage}",
                        DuplicateCheck = "Same degree, specialization, and institution combination not allowed for a user"
                    }
                };

                _logger.LogInformation("Validation rules retrieved successfully");

                return new Result<object>
                {
                    Success = true,
                    Data = rules,
                    Message = "Validation rules retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving validation rules");
                return new Result<object>
                {
                    Success = false,
                    Message = "Failed to retrieve validation rules",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // LEGACY METHODS (for backward compatibility)
        [Obsolete("Use CreateEducationalQualificationAsync instead")]
        public async Task<EducationalQualification> AddAsync(EducationalQualification entity)
        {
            _logger.LogWarning("Using obsolete AddAsync method. Consider using CreateEducationalQualificationAsync instead. UserId: {UserId}, Degree: {Degree}", 
                entity.UserId, entity.Qualification);
            
            await _context.EducationalQualifications.AddAsync(entity);
            await _context.SaveChangesAsync();
            return entity;
        }

        [Obsolete("Use UpdateEducationalQualificationAsync instead")]
        public async Task<EducationalQualification?> UpdateAsync(EducationalQualification entity)
        {
            _logger.LogWarning("Using obsolete UpdateAsync method. Consider using UpdateEducationalQualificationAsync instead. QualificationId: {QualificationId}, UserId: {UserId}", 
                entity.Id, entity.UserId);
            
            var existing = await _context.EducationalQualifications.FindAsync(entity.Id);
            if (existing == null) return null;

            _context.Entry(existing).CurrentValues.SetValues(entity);
            await _context.SaveChangesAsync();
            return existing;
        }
    }
}