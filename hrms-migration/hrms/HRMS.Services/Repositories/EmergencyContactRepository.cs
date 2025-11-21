using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

namespace HRMS.Services.Repositories
{
    public class EmergencyContactRepository : IEmergencyContactRepository
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<EmergencyContactRepository> _logger;

        // Business rules constants
        private const int MaxEmergencyContactsPerUser = 5;
        private const int MaxPrimaryContacts = 1;
        private const int MinNameLength = 2;
        private const int MaxNameLength = 150;
        private const int MinPhoneLength = 7;
        private const int MaxPhoneLength = 25;

        public EmergencyContactRepository(ApplicationDbContext dbContext, IGenericUserClientRepository userClient, ILogger<EmergencyContactRepository> logger)
        {
            _dbContext = dbContext;
            _userClient = userClient ?? throw new ArgumentNullException(nameof(userClient));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<Result<IEnumerable<UserEmergencyContact>>> GetAllAsync()
        {
            _logger.LogInformation("Retrieving all emergency contacts");

            try
            {
                var contacts = await _dbContext.EmergencyContacts
                    .AsNoTracking()
                    .OrderBy(c => c.Name)
                    .ToListAsync();

                _logger.LogInformation("Emergency contacts retrieved successfully. Count: {Count}", contacts.Count);

                return new Result<IEnumerable<UserEmergencyContact>>
                {
                    Success = true,
                    Data = contacts,
                    Message = "Emergency contacts retrieved successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving emergency contacts");
                return new Result<IEnumerable<UserEmergencyContact>>
                {
                    Success = false,
                    Data = null,
                    Message = "An error occurred while retrieving emergency contacts.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        public async Task<Result<IEnumerable<UserEmergencyContact>>> GetByUserAsync(Guid userId)
        {
            _logger.LogInformation("Retrieving emergency contacts by user. UserId: {UserId}", userId);

            try
            {
                // Validate user exists first
                _logger.LogDebug("Validating user existence. UserId: {UserId}", userId);
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.Success)
                {
                    _logger.LogWarning("User validation failed. UserId: {UserId}, Error: {Error}", userId, userValidation.Message);
                    return new Result<IEnumerable<UserEmergencyContact>>
                    {
                        Success = false,
                        Data = null,
                        Message = userValidation.Message,
                        StatusCode = userValidation.StatusCode,
                        Errors = userValidation.Errors
                    };
                }

                var contacts = await _dbContext.EmergencyContacts
                    .AsNoTracking()
                    .Where(c => c.UserId == userId)
                    .OrderByDescending(c => c.IsPrimary)
                    .ThenBy(c => c.Name)
                    .ToListAsync();

                _logger.LogInformation("User emergency contacts retrieved successfully. UserId: {UserId}, Count: {Count}, PrimaryContacts: {PrimaryContacts}", 
                    userId, contacts.Count, contacts.Count(c => c.IsPrimary));

                return new Result<IEnumerable<UserEmergencyContact>>
                {
                    Success = true,
                    Data = contacts,
                    Message = "User emergency contacts retrieved successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user emergency contacts. UserId: {UserId}", userId);
                return new Result<IEnumerable<UserEmergencyContact>>
                {
                    Success = false,
                    Data = null,
                    Message = "An error occurred while retrieving user emergency contacts.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        public async Task<Result<UserEmergencyContact?>> GetByIdAsync(int id)
        {
            _logger.LogInformation("Retrieving emergency contact by ID. EmergencyContactId: {EmergencyContactId}", id);

            try
            {
                if (id <= 0)
                {
                    _logger.LogWarning("Invalid emergency contact ID provided. EmergencyContactId: {EmergencyContactId}", id);
                    return new Result<UserEmergencyContact?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Invalid emergency contact ID.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "ID must be greater than 0", ErrorCode = 400 } 
                        }
                    };
                }

                var contact = await _dbContext.EmergencyContacts.FindAsync(id);

                if (contact == null)
                {
                    _logger.LogWarning("Emergency contact not found. EmergencyContactId: {EmergencyContactId}", id);
                    return new Result<UserEmergencyContact?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Emergency contact not found.",
                        StatusCode = "404",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Emergency contact with the specified ID does not exist", ErrorCode = 404 } 
                        }
                    };
                }

                _logger.LogInformation("Emergency contact retrieved successfully. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, IsPrimary: {IsPrimary}", 
                    id, contact.UserId, contact.Name, contact.Relationship, contact.IsPrimary);

                return new Result<UserEmergencyContact?>
                {
                    Success = true,
                    Data = contact,
                    Message = "Emergency contact retrieved successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving emergency contact. EmergencyContactId: {EmergencyContactId}", id);
                return new Result<UserEmergencyContact?>
                {
                    Success = false,
                    Data = null,
                    Message = "An error occurred while retrieving the emergency contact.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        public async Task<Result<bool>> DeleteAsync(int id)
        {
            _logger.LogInformation("Deleting emergency contact. EmergencyContactId: {EmergencyContactId}", id);

            try
            {
                var entity = await _dbContext.EmergencyContacts.FindAsync(id);
                if (entity == null)
                {
                    _logger.LogWarning("Emergency contact not found for deletion. EmergencyContactId: {EmergencyContactId}", id);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Emergency contact not found.",
                        StatusCode = "404",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Emergency contact with the specified ID does not exist", ErrorCode = 404 } 
                        }
                    };
                }

                _logger.LogDebug("Removing emergency contact from database. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    id, entity.UserId, entity.Name, entity.Relationship);

                _dbContext.EmergencyContacts.Remove(entity);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Emergency contact deleted successfully. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}", 
                    id, entity.UserId);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Emergency contact deleted successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting emergency contact. EmergencyContactId: {EmergencyContactId}", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "An error occurred while deleting the emergency contact.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        // GENERIC USER VALIDATION METHOD
        public async Task<Result<bool>> ValidateUserExistsAsync(Guid userId)
        {
            _logger.LogDebug("Validating user existence. UserId: {UserId}", userId);

            try
            {
                if (userId == Guid.Empty)
                {
                    _logger.LogDebug("Invalid userId format (empty GUID). UserId: {UserId}", userId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Invalid userId format.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "UserId cannot be empty", ErrorCode = 400 } 
                        }
                    };
                }

                var result = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{userId}");
                if (!result.Success || !result.Data)
                {
                    _logger.LogDebug("User does not exist. UserId: {UserId}", userId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Invalid userId. The specified user does not exist in the system.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "User not found", ErrorCode = 400 } 
                        }
                    };
                }

                _logger.LogDebug("User validation successful. UserId: {UserId}", userId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "User validation successful.",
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
                    Message = $"Unable to validate userId due to system error: {ex.Message}",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        // COMPREHENSIVE CREATE METHOD
        public async Task<Result<UserEmergencyContact>> CreateEmergencyContactAsync(EmergencyContactCreateDto dto)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting emergency contact creation. OperationId: {OperationId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, IsPrimary: {IsPrimary}", 
                operationId, dto.UserId, dto.Name, dto.Relationship, dto.IsPrimary);

            try
            {
                // Comprehensive validation
                _logger.LogDebug("Starting comprehensive validation. OperationId: {OperationId}", operationId);
                var validation = await ValidateCreateRequestAsync(dto);
                if (!validation.Success)
                {
                    _logger.LogWarning("Create validation failed. OperationId: {OperationId}, UserId: {UserId}, Error: {Error}", 
                        operationId, dto.UserId, validation.Message);
                    return new Result<UserEmergencyContact>
                    {
                        Success = false,
                        Data = null,
                        Message = validation.Message,
                        StatusCode = validation.StatusCode,
                        Errors = validation.Errors
                    };
                }

                _logger.LogDebug("Creating emergency contact entity. OperationId: {OperationId}", operationId);
                var entity = new UserEmergencyContact
                {
                    Id = 0,
                    UserId = dto.UserId,
                    Name = dto.Name.Trim(),
                    Relationship = dto.Relationship.Trim(),
                    PhoneNumber = dto.PhoneNumber.Trim(),
                    AlternatePhoneNumber = dto.AlternatePhoneNumber?.Trim(),
                    IsPrimary = dto.IsPrimary
                };

                _dbContext.EmergencyContacts.Add(entity);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Emergency contact created successfully. OperationId: {OperationId}, EmergencyContactId: {EmergencyContactId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, IsPrimary: {IsPrimary}", 
                    operationId, entity.Id, dto.UserId, dto.Name, dto.Relationship, dto.IsPrimary);

                return new Result<UserEmergencyContact>
                {
                    Success = true,
                    Data = entity,
                    Message = "Emergency contact created successfully.",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating emergency contact. OperationId: {OperationId}, UserId: {UserId}, Name: {Name}", 
                    operationId, dto.UserId, dto.Name);
                return new Result<UserEmergencyContact>
                {
                    Success = false,
                    Data = null,
                    Message = "An error occurred while creating the emergency contact.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        // COMPREHENSIVE UPDATE METHOD
        public async Task<Result<UserEmergencyContact>> UpdateEmergencyContactAsync(int id, EmergencyContactCreateDto dto)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting emergency contact update. OperationId: {OperationId}, EmergencyContactId: {EmergencyContactId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, IsPrimary: {IsPrimary}", 
                operationId, id, dto.UserId, dto.Name, dto.Relationship, dto.IsPrimary);

            try
            {
                var existingResult = await GetByIdAsync(id);
                if (!existingResult.Success || existingResult.Data == null)
                {
                    _logger.LogWarning("Emergency contact not found for update. OperationId: {OperationId}, EmergencyContactId: {EmergencyContactId}", 
                        operationId, id);
                    return new Result<UserEmergencyContact>
                    {
                        Success = false,
                        Data = null,
                        Message = "Emergency contact not found.",
                        StatusCode = "404",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Emergency contact with the specified ID does not exist", ErrorCode = 404 } 
                        }
                    };
                }

                var existing = existingResult.Data;

                _logger.LogDebug("Updating emergency contact properties. OperationId: {OperationId}, EmergencyContactId: {EmergencyContactId}, OldName: {OldName}, NewName: {NewName}, OldRelationship: {OldRelationship}, NewRelationship: {NewRelationship}, OldIsPrimary: {OldIsPrimary}, NewIsPrimary: {NewIsPrimary}", 
                    operationId, id, existing.Name, dto.Name, existing.Relationship, dto.Relationship, existing.IsPrimary, dto.IsPrimary);

                // Comprehensive validation
                var validation = await ValidateUpdateRequestAsync(id, dto, existing.UserId);
                if (!validation.Success)
                {
                    _logger.LogWarning("Update validation failed. OperationId: {OperationId}, EmergencyContactId: {EmergencyContactId}, Error: {Error}", 
                        operationId, id, validation.Message);
                    return new Result<UserEmergencyContact>
                    {
                        Success = false,
                        Data = null,
                        Message = validation.Message,
                        StatusCode = validation.StatusCode,
                        Errors = validation.Errors
                    };
                }

                existing.UserId = dto.UserId;
                existing.Name = dto.Name.Trim();
                existing.Relationship = dto.Relationship.Trim();
                existing.PhoneNumber = dto.PhoneNumber.Trim();
                existing.AlternatePhoneNumber = dto.AlternatePhoneNumber?.Trim();
                existing.IsPrimary = dto.IsPrimary;

                _dbContext.EmergencyContacts.Update(existing);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Emergency contact updated successfully. OperationId: {OperationId}, EmergencyContactId: {EmergencyContactId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, IsPrimary: {IsPrimary}", 
                    operationId, id, dto.UserId, dto.Name, dto.Relationship, dto.IsPrimary);

                return new Result<UserEmergencyContact>
                {
                    Success = true,
                    Data = existing,
                    Message = "Emergency contact updated successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating emergency contact. OperationId: {OperationId}, EmergencyContactId: {EmergencyContactId}, UserId: {UserId}", 
                    operationId, id, dto.UserId);
                return new Result<UserEmergencyContact>
                {
                    Success = false,
                    Data = null,
                    Message = "An error occurred while updating the emergency contact.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        // USER STATISTICS METHOD
        public async Task<Result<object>> GetUserStatsAsync(Guid userId)
        {
            _logger.LogInformation("Retrieving user statistics for emergency contacts. UserId: {UserId}", userId);

            try
            {
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.Success)
                {
                    _logger.LogWarning("User validation failed for stats. UserId: {UserId}, Error: {Error}", userId, userValidation.Message);
                    return new Result<object>
                    {
                        Success = false,
                        Data = null,
                        Message = userValidation.Message,
                        StatusCode = userValidation.StatusCode,
                        Errors = userValidation.Errors
                    };
                }

                var contactsResult = await GetByUserAsync(userId);
                if (!contactsResult.Success)
                {
                    _logger.LogWarning("Failed to retrieve contacts for stats. UserId: {UserId}, Error: {Error}", userId, contactsResult.Message);
                    return new Result<object>
                    {
                        Success = false,
                        Data = null,
                        Message = contactsResult.Message,
                        StatusCode = contactsResult.StatusCode,
                        Errors = contactsResult.Errors
                    };
                }

                var contacts = contactsResult.Data ?? new List<UserEmergencyContact>();
                var primaryContacts = contacts.Where(c => c.IsPrimary);

                var stats = new
                {
                    UserId = userId,
                    TotalEmergencyContacts = contacts.Count(),
                    MaxEmergencyContacts = MaxEmergencyContactsPerUser,
                    RemainingSlots = Math.Max(0, MaxEmergencyContactsPerUser - contacts.Count()),
                    PrimaryContacts = primaryContacts.Count(),
                    MaxPrimaryContacts = MaxPrimaryContacts,
                    CanAddMore = contacts.Count() < MaxEmergencyContactsPerUser,
                    CanAddPrimary = primaryContacts.Count() < MaxPrimaryContacts,
                    RelationshipBreakdown = contacts
                        .GroupBy(c => c.Relationship)
                        .Select(g => new { Relationship = g.Key, Count = g.Count() })
                        .ToList(),
                    ContactsList = contacts.Select(c => new
                    {
                        c.Id,
                        c.Name,
                        c.Relationship,
                        c.PhoneNumber,
                        c.IsPrimary
                    }).ToList()
                };

                _logger.LogInformation("User statistics retrieved successfully. UserId: {UserId}, TotalContacts: {TotalContacts}, PrimaryContacts: {PrimaryContacts}, RemainingSlots: {RemainingSlots}", 
                    userId, stats.TotalEmergencyContacts, stats.PrimaryContacts, stats.RemainingSlots);

                return new Result<object>
                {
                    Success = true,
                    Data = stats,
                    Message = "User statistics retrieved successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user statistics. UserId: {UserId}", userId);
                return new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = "An error occurred while retrieving user statistics.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        // VALIDATION RULES METHODS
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
                        MaxEmergencyContactsPerUser = MaxEmergencyContactsPerUser,
                        MaxPrimaryContacts = MaxPrimaryContacts,
                        MinNameLength = MinNameLength,
                        MaxNameLength = MaxNameLength,
                        MinPhoneLength = MinPhoneLength,
                        MaxPhoneLength = MaxPhoneLength
                    },
                    SupportedFormats = GetPhoneValidationRules(),
                    ValidationRules = new
                    {
                        RequiredFields = new[] { "PhoneNumber", "Name", "Relationship" },
                        OptionalFields = new[] { "AlternatePhoneNumber" },
                        DuplicateCheck = "Same number cannot be used for both fields",
                        AllowedRelationships = GetValidRelationships()
                    }
                };

                _logger.LogInformation("Validation rules retrieved successfully");

                return new Result<object>
                {
                    Success = true,
                    Data = rules,
                    Message = "Validation rules retrieved successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving validation rules");
                return new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = "An error occurred while retrieving validation rules.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        public Result<object> GetPhoneValidationRules()
        {
            _logger.LogDebug("Retrieving phone validation rules");

            try
            {
                var rules = new
                {
                    SupportedFormats = new
                    {
                        Mobile = new
                        {
                            Format = "10 digits starting with 6, 7, 8, or 9",
                            Examples = new[] { "9876543210", "8765432109", "7654321098", "6543210987" }
                        },
                        International = new
                        {
                            Format = "+91 followed by 10-digit mobile",
                            Examples = new[] { "+91 9876543210", "+919876543210", "+91-9876543210" }
                        },
                        Landline = new
                        {
                            Format = "STD code + number with separators",
                            Examples = new[]
                            {
                                "011-12345678",    // Delhi
                                "022-12345678",    // Mumbai  
                                "080-12345678",    // Bangalore
                                "044-12345678",    // Chennai
                                "0471-234567",     // Thiruvananthapuram
                                "(011) 12345678",  // With parentheses
                                "+91-11-12345678", // International landline
                                "11-12345678"      // Without prefix
                            }
                        }
                    },
                    ValidationRules = new
                    {
                        RequiredFields = new[] { "PhoneNumber" },
                        OptionalFields = new[] { "AlternatePhoneNumber" },
                        DuplicateCheck = "Same number cannot be used for both fields",
                        LengthLimits = new { Min = 7, Max = 25 }
                    }
                };

                _logger.LogDebug("Phone validation rules retrieved successfully");

                return new Result<object>
                {
                    Success = true,
                    Data = rules,
                    Message = "Phone validation rules retrieved successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving phone validation rules");
                return new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = "An error occurred while retrieving phone validation rules.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        // DUPLICATE CHECK METHOD
        public async Task<Result<bool>> IsDuplicateContactAsync(Guid userId, string name, string phoneNumber, string relationship, int? excludeId = null)
        {
            _logger.LogDebug("Checking for duplicate emergency contact. UserId: {UserId}, Name: {Name}, PhoneNumber: {PhoneNumber}, Relationship: {Relationship}, ExcludeId: {ExcludeId}", 
                userId, name, phoneNumber, relationship, excludeId);

            try
            {
                var query = _dbContext.EmergencyContacts
                    .Where(c => c.UserId == userId
                        && c.Name == name
                        && c.PhoneNumber == phoneNumber
                        && c.Relationship == relationship);

                if (excludeId.HasValue)
                {
                    query = query.Where(c => c.Id != excludeId.Value);
                }

                var isDuplicate = await query.AnyAsync();

                _logger.LogDebug("Duplicate check completed. UserId: {UserId}, IsDuplicate: {IsDuplicate}, ExcludeId: {ExcludeId}", 
                    userId, isDuplicate, excludeId);

                return new Result<bool>
                {
                    Success = true,
                    Data = isDuplicate,
                    Message = isDuplicate ? "Duplicate contact found." : "No duplicate contact found.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking for duplicate contacts. UserId: {UserId}, Name: {Name}, PhoneNumber: {PhoneNumber}", 
                    userId, name, phoneNumber);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "An error occurred while checking for duplicate contacts.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        // LEGACY METHODS (for backward compatibility)
        [Obsolete("Use CreateEmergencyContactAsync instead")]
        public async Task<(UserEmergencyContact? Contact, string? ErrorMessage)> AddAsync(EmergencyContactCreateDto dto)
        {
            _logger.LogWarning("Using obsolete AddAsync method. Consider using CreateEmergencyContactAsync instead. UserId: {UserId}, Name: {Name}", 
                dto.UserId, dto.Name);
            
            var result = await CreateEmergencyContactAsync(dto);
            return (result.Data, result.Success ? null : result.Message);
        }

        [Obsolete("Use UpdateEmergencyContactAsync instead")]
        public async Task<(UserEmergencyContact? Contact, string? ErrorMessage)> UpdateAsync(int id, EmergencyContactCreateDto dto)
        {
            _logger.LogWarning("Using obsolete UpdateAsync method. Consider using UpdateEmergencyContactAsync instead. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}", 
                id, dto.UserId);
            
            var result = await UpdateEmergencyContactAsync(id, dto);
            return (result.Data, result.Success ? null : result.Message);
        }

        // PRIVATE VALIDATION METHODS
        private async Task<Result<bool>> ValidateCreateRequestAsync(EmergencyContactCreateDto dto)
        {
            _logger.LogDebug("Starting create request validation. UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, IsPrimary: {IsPrimary}", 
                dto.UserId, dto.Name, dto.Relationship, dto.IsPrimary);

            try
            {
                // User existence validation
                var userValidation = await ValidateUserExistsAsync(dto.UserId);
                if (!userValidation.Success)
                {
                    _logger.LogWarning("User validation failed in create request. UserId: {UserId}", dto.UserId);
                    return userValidation;
                }

                // Field validation
                var fieldValidation = ValidateEmergencyContact(dto);
                if (!fieldValidation.Success)
                {
                    _logger.LogWarning("Field validation failed in create request. UserId: {UserId}, Error: {Error}", dto.UserId, fieldValidation.Message);
                    return fieldValidation;
                }

                // Business rules validation
                var businessRulesValidation = await ValidateBusinessRulesForCreateAsync(dto.UserId, dto.IsPrimary);
                if (!businessRulesValidation.Success)
                {
                    _logger.LogWarning("Business rules validation failed in create request. UserId: {UserId}, IsPrimary: {IsPrimary}, Error: {Error}", 
                        dto.UserId, dto.IsPrimary, businessRulesValidation.Message);
                    return businessRulesValidation;
                }

                // Duplicate validation
                var duplicateResult = await IsDuplicateContactAsync(dto.UserId, dto.Name, dto.PhoneNumber, dto.Relationship);
                if (!duplicateResult.Success)
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = duplicateResult.Message,
                        StatusCode = duplicateResult.StatusCode,
                        Errors = duplicateResult.Errors
                    };

                if (duplicateResult.Data)
                {
                    _logger.LogWarning("Duplicate emergency contact found in create request. UserId: {UserId}, Name: {Name}, PhoneNumber: {PhoneNumber}, Relationship: {Relationship}", 
                        dto.UserId, dto.Name, dto.PhoneNumber, dto.Relationship);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "An emergency contact with these details already exists for this user.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Duplicate contact", ErrorCode = 400 } 
                        }
                    };
                }

                _logger.LogDebug("Create request validation passed. UserId: {UserId}", dto.UserId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Request validation successful.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during create request validation. UserId: {UserId}", dto.UserId);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "An error occurred during request validation.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        private async Task<Result<bool>> ValidateUpdateRequestAsync(int id, EmergencyContactCreateDto dto, Guid originalUserId)
        {
            _logger.LogDebug("Starting update request validation. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, OriginalUserId: {OriginalUserId}", 
                id, dto.UserId, dto.Name, dto.Relationship, originalUserId);

            try
            {
                // User existence validation (if UserId is being changed)
                if (originalUserId != dto.UserId)
                {
                    _logger.LogDebug("UserId change detected, validating new user. EmergencyContactId: {EmergencyContactId}, OriginalUserId: {OriginalUserId}, NewUserId: {NewUserId}", 
                        id, originalUserId, dto.UserId);
                    var userValidation = await ValidateUserExistsAsync(dto.UserId);
                    if (!userValidation.Success)
                    {
                        _logger.LogWarning("New user validation failed in update request. EmergencyContactId: {EmergencyContactId}, NewUserId: {NewUserId}", id, dto.UserId);
                        return userValidation;
                    }
                }

                // Field validation
                var fieldValidation = ValidateEmergencyContact(dto);
                if (!fieldValidation.Success)
                {
                    _logger.LogWarning("Field validation failed in update request. EmergencyContactId: {EmergencyContactId}, Error: {Error}", id, fieldValidation.Message);
                    return fieldValidation;
                }

                // Business rules validation
                var businessRulesValidation = await ValidateBusinessRulesForUpdateAsync(id, dto.UserId, dto.IsPrimary);
                if (!businessRulesValidation.Success)
                {
                    _logger.LogWarning("Business rules validation failed in update request. EmergencyContactId: {EmergencyContactId}, IsPrimary: {IsPrimary}, Error: {Error}", 
                        id, dto.IsPrimary, businessRulesValidation.Message);
                    return businessRulesValidation;
                }

                // Duplicate validation (excluding current record)
                var duplicateResult = await IsDuplicateContactAsync(dto.UserId, dto.Name, dto.PhoneNumber, dto.Relationship, id);
                if (!duplicateResult.Success)
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = duplicateResult.Message,
                        StatusCode = duplicateResult.StatusCode,
                        Errors = duplicateResult.Errors
                    };

                if (duplicateResult.Data)
                {
                    _logger.LogWarning("Duplicate emergency contact found in update request. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}, Name: {Name}, PhoneNumber: {PhoneNumber}, Relationship: {Relationship}", 
                        id, dto.UserId, dto.Name, dto.PhoneNumber, dto.Relationship);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Another emergency contact with these details already exists for this user.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Duplicate contact", ErrorCode = 400 } 
                        }
                    };
                }

                _logger.LogDebug("Update request validation passed. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}", id, dto.UserId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Update request validation successful.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during update request validation. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}", id, dto.UserId);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "An error occurred during update request validation.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        private async Task<Result<bool>> ValidateBusinessRulesForCreateAsync(Guid userId, bool isPrimary)
        {
            _logger.LogDebug("Validating business rules for create. UserId: {UserId}, IsPrimary: {IsPrimary}", userId, isPrimary);

            try
            {
                var existingContactsResult = await GetByUserAsync(userId);
                if (!existingContactsResult.Success)
                {
                    _logger.LogWarning("Failed to retrieve existing contacts for business rules validation. UserId: {UserId}, Error: {Error}", 
                        userId, existingContactsResult.Message);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = existingContactsResult.Message,
                        StatusCode = existingContactsResult.StatusCode,
                        Errors = existingContactsResult.Errors
                    };
                }

                var existingContacts = existingContactsResult.Data ?? new List<UserEmergencyContact>();

                _logger.LogDebug("Business rules validation - current stats. UserId: {UserId}, ExistingContactsCount: {ExistingContactsCount}, MaxAllowed: {MaxAllowed}, IsPrimary: {IsPrimary}", 
                    userId, existingContacts.Count(), MaxEmergencyContactsPerUser, isPrimary);

                // Check maximum contacts limit
                if (existingContacts.Count() >= MaxEmergencyContactsPerUser)
                {
                    _logger.LogWarning("Maximum emergency contacts limit exceeded. UserId: {UserId}, CurrentCount: {CurrentCount}, MaxAllowed: {MaxAllowed}", 
                        userId, existingContacts.Count(), MaxEmergencyContactsPerUser);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"Maximum emergency contacts limit ({MaxEmergencyContactsPerUser}) reached for this user.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Contact limit exceeded", ErrorCode = 400 } 
                        }
                    };
                }

                // Check primary contact limit
                if (isPrimary)
                {
                    var primaryCount = existingContacts.Count(c => c.IsPrimary);
                    if (primaryCount >= MaxPrimaryContacts)
                    {
                        _logger.LogWarning("Primary contact limit exceeded. UserId: {UserId}, CurrentPrimaryCount: {CurrentPrimaryCount}, MaxPrimaryAllowed: {MaxPrimaryAllowed}", 
                            userId, primaryCount, MaxPrimaryContacts);
                        return new Result<bool>
                        {
                            Success = false,
                            Data = false,
                            Message = $"Only {MaxPrimaryContacts} primary emergency contact is allowed per user.",
                            StatusCode = "400",
                            Errors = new List<Errors> 
                            { 
                                new() { Id = 1, ErrorMessage = "Primary contact limit exceeded", ErrorCode = 400 } 
                            }
                        };
                    }
                }

                _logger.LogDebug("Business rules validation passed for create. UserId: {UserId}", userId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Business rules validation successful.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating business rules for create. UserId: {UserId}", userId);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "An error occurred while validating business rules.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        private async Task<Result<bool>> ValidateBusinessRulesForUpdateAsync(int id, Guid userId, bool isPrimary)
        {
            _logger.LogDebug("Validating business rules for update. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}, IsPrimary: {IsPrimary}", 
                id, userId, isPrimary);

            try
            {
                var existingContactsResult = await GetByUserAsync(userId);
                if (!existingContactsResult.Success)
                {
                    _logger.LogWarning("Failed to retrieve existing contacts for update business rules validation. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}, Error: {Error}", 
                        id, userId, existingContactsResult.Message);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = existingContactsResult.Message,
                        StatusCode = existingContactsResult.StatusCode,
                        Errors = existingContactsResult.Errors
                    };
                }

                var existingContacts = existingContactsResult.Data ?? new List<UserEmergencyContact>();

                // Check primary contact limit (excluding current record)
                if (isPrimary)
                {
                    var otherPrimaryContacts = existingContacts.Where(c => c.Id != id && c.IsPrimary);
                    if (otherPrimaryContacts.Any())
                    {
                        _logger.LogWarning("Primary contact limit would be exceeded in update. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}, OtherPrimaryContactsCount: {OtherPrimaryContactsCount}", 
                            id, userId, otherPrimaryContacts.Count());
                        return new Result<bool>
                        {
                            Success = false,
                            Data = false,
                            Message = $"Only {MaxPrimaryContacts} primary emergency contact is allowed per user.",
                            StatusCode = "400",
                            Errors = new List<Errors> 
                            { 
                                new() { Id = 1, ErrorMessage = "Primary contact limit exceeded", ErrorCode = 400 } 
                            }
                        };
                    }
                }

                _logger.LogDebug("Business rules validation passed for update. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}", id, userId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Business rules validation successful.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating business rules for update. EmergencyContactId: {EmergencyContactId}, UserId: {UserId}", id, userId);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "An error occurred while validating business rules.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        private static Result<bool> ValidateEmergencyContact(EmergencyContactCreateDto dto)
        {
            try
            {
                // Name validation
                if (string.IsNullOrWhiteSpace(dto.Name))
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Name is required.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Name cannot be empty", ErrorCode = 400 } 
                        }
                    };

                if (dto.Name.Trim().Length < MinNameLength)
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"Name must be at least {MinNameLength} characters long.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Name too short", ErrorCode = 400 } 
                        }
                    };

                if (dto.Name.Trim().Length > MaxNameLength)
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"Name cannot exceed {MaxNameLength} characters.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Name too long", ErrorCode = 400 } 
                        }
                    };

                if (!Regex.IsMatch(dto.Name.Trim(), @"^[A-Za-z\s\.]+$"))
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Name can only contain letters, spaces, and periods.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Name contains invalid characters", ErrorCode = 400 } 
                        }
                    };

                // Relationship validation
                if (string.IsNullOrWhiteSpace(dto.Relationship))
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Relationship is required.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Relationship cannot be empty", ErrorCode = 400 } 
                        }
                    };

                if (!IsValidRelationship(dto.Relationship.Trim()))
                {
                    var allowedRelationships = string.Join(", ", GetValidRelationships());
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"Invalid relationship type. Allowed relationships: {allowedRelationships}",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Invalid relationship", ErrorCode = 400 } 
                        }
                    };
                }

                // Phone number validation
                if (string.IsNullOrWhiteSpace(dto.PhoneNumber))
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Primary phone number is required.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Phone number cannot be empty", ErrorCode = 400 } 
                        }
                    };

                var phoneValidation = ValidatePhoneOrLandlineNumber(dto.PhoneNumber.Trim(), "Primary phone");
                if (!phoneValidation.Success)
                    return phoneValidation;

                // Alternate phone validation (optional)
                if (!string.IsNullOrWhiteSpace(dto.AlternatePhoneNumber))
                {
                    var altPhoneValidation = ValidatePhoneOrLandlineNumber(dto.AlternatePhoneNumber.Trim(), "Alternate phone");
                    if (!altPhoneValidation.Success)
                        return altPhoneValidation;

                    // Prevent duplicate phone numbers
                    if (NormalizePhoneNumber(dto.PhoneNumber.Trim()) == NormalizePhoneNumber(dto.AlternatePhoneNumber.Trim()))
                        return new Result<bool>
                        {
                            Success = false,
                            Data = false,
                            Message = "Primary and alternate phone numbers cannot be the same.",
                            StatusCode = "400",
                            Errors = new List<Errors> 
                            { 
                                new() { Id = 1, ErrorMessage = "Duplicate phone numbers", ErrorCode = 400 } 
                            }
                        };
                }

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Emergency contact validation successful.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "An error occurred while validating the emergency contact.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        private static Result<bool> ValidatePhoneOrLandlineNumber(string phoneNumber, string fieldName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(phoneNumber))
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"{fieldName} number cannot be empty.",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Phone number cannot be empty", ErrorCode = 400 } 
                        }
                    };

                var cleanNumber = phoneNumber.Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "");

                // Mobile number patterns
                var mobilePattern = @"^[6-9]\d{9}$";
                var intlMobilePattern = @"^\+91\s?-?[6-9]\d{9}$";

                if (Regex.IsMatch(cleanNumber, mobilePattern) || Regex.IsMatch(phoneNumber, intlMobilePattern))
                {
                    return new Result<bool>
                    {
                        Success = true,
                        Data = true,
                        Message = "Phone number validation successful.",
                        StatusCode = "200"
                    };
                }

                // Landline number patterns
                var landlineValidation = ValidateLandlineNumber(phoneNumber);
                if (landlineValidation.Success)
                {
                    return new Result<bool>
                    {
                        Success = true,
                        Data = true,
                        Message = "Landline number validation successful.",
                        StatusCode = "200"
                    };
                }

                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"{fieldName} number format is invalid. Supported formats:\n" +
                              "Mobile: 10 digits (6/7/8/9xxxxxxx) or +91-xxxxxxxxxx\n" +
                              "Landline: STD-Number (e.g., 011-12345678, (022) 12345678, +91-11-12345678)",
                    StatusCode = "400",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = "Invalid phone number format", ErrorCode = 400 } 
                    }
                };
            }
            catch (Exception ex)
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "An error occurred while validating the phone number.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        private static Result<bool> ValidateLandlineNumber(string landlineNumber)
        {
            try
            {
                var landlinePatterns = new[]
                {
                    @"^0\d{2,4}-\d{6,8}$",         // 011-12345678 (with 0 prefix)
                    @"^91-\d{2,4}-\d{6,8}$",       // 91-11-12345678 (country code)
                    @"^\d{2,4}-\d{6,8}$",          // 11-12345678 (direct STD)
                    @"^0\d{2,4}\s\d{6,8}$",        // 011 12345678 (space instead of hyphen)
                    @"^\(\d{2,4}\)\s?\d{6,8}$",    // (011) 12345678 or (011)12345678
                    @"^\+91-\d{2,4}-\d{6,8}$",     // +91-11-12345678 (international)
                    @"^\+91\s\d{2,4}\s\d{6,8}$"    // +91 11 12345678 (international with spaces)
                };

                var isValidLandline = landlinePatterns.Any(pattern => Regex.IsMatch(landlineNumber, pattern));

                if (!isValidLandline)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Invalid landline format",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Invalid landline format", ErrorCode = 400 } 
                        }
                    };
                }

                var totalDigits = Regex.Matches(landlineNumber, @"\d").Count;
                if (totalDigits < 8 || totalDigits > 15)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Landline number should have 8-15 digits total",
                        StatusCode = "400",
                        Errors = new List<Errors> 
                        { 
                            new() { Id = 1, ErrorMessage = "Invalid landline digit count", ErrorCode = 400 } 
                        }
                    };
                }

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Landline validation successful.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "An error occurred while validating the landline number.",
                    StatusCode = "500",
                    Errors = new List<Errors> 
                    { 
                        new() { Id = 1, ErrorMessage = ex.Message, ErrorCode = 500 } 
                    }
                };
            }
        }

        private static string NormalizePhoneNumber(string phoneNumber)
        {
            var normalized = Regex.Replace(phoneNumber, @"[^\d]", "");

            if (normalized.StartsWith("91") && normalized.Length > 10)
                normalized = normalized[2..];

            return normalized;
        }

        private static bool IsValidRelationship(string relationship)
        {
            var validRelationships = GetValidRelationships();
            return validRelationships.Contains(relationship, StringComparer.OrdinalIgnoreCase);
        }

        private static string[] GetValidRelationships()
        {
            return new[]
            {
                "Father", "Mother", "Spouse", "Brother", "Sister", "Son", "Daughter",
                "Uncle", "Aunt", "Grandfather", "Grandmother", "Cousin", "Friend",
                "Colleague", "Neighbor", "Guardian", "Father-in-law", "Mother-in-law",
                "Brother-in-law", "Sister-in-law", "Other"
            };
        }
    }
}