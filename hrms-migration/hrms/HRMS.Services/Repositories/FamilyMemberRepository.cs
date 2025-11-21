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

namespace HRMS.Services.Repositories
{
    public class FamilyMemberRepository : IFamilyMemberRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<FamilyMemberRepository> _logger;

        // Business rules constants
        private static readonly DateOnly MinAllowedDate = new(1900, 1, 1);
        private static readonly int MaxAllowedAge = 90;
        private const int MaxFamilyMembersPerUser = 10;
        private const int MaxDependentsPerUser = 5;
        private const int MinNameLength = 2;
        private const int MaxNameLength = 150;
        private const int MaxDependentAge = 25;

        public FamilyMemberRepository(ApplicationDbContext context, IGenericUserClientRepository userClient, ILogger<FamilyMemberRepository> logger)
        {
            _context = context;
            _userClient = userClient ?? throw new ArgumentNullException(nameof(userClient));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<Result<IEnumerable<FamilyMember>>> GetAllAsync()
        {
            _logger.LogInformation("Retrieving all family members");

            try
            {
                var familyMembers = await _context.FamilyMembers
                    .AsNoTracking()
                    .OrderBy(f => f.Name)
                    .ToListAsync();

                _logger.LogInformation("Family members retrieved successfully. Count: {Count}", familyMembers.Count);

                return new Result<IEnumerable<FamilyMember>>
                {
                    Success = true,
                    Data = familyMembers,
                    Message = "Family members retrieved successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving family members");
                return new Result<IEnumerable<FamilyMember>>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to retrieve family members.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<IEnumerable<FamilyMember>>> GetByUserAsync(Guid userId)
        {
            _logger.LogInformation("Retrieving family members by user. UserId: {UserId}", userId);

            try
            {
                // Validate user exists
                _logger.LogDebug("Validating user existence. UserId: {UserId}", userId);
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.Success)
                {
                    _logger.LogWarning("User validation failed. UserId: {UserId}, Error: {Error}", userId, userValidation.Message);
                    return new Result<IEnumerable<FamilyMember>>
                    {
                        Success = false,
                        Data = null,
                        Message = userValidation.Message,
                        StatusCode = "400",
                        Errors = userValidation.Errors
                    };
                }

                var familyMembers = await _context.FamilyMembers
                    .AsNoTracking()
                    .Where(f => f.UserId == userId)
                    .OrderBy(f => f.Name)
                    .ToListAsync();

                _logger.LogInformation("User family members retrieved successfully. UserId: {UserId}, Count: {Count}", userId, familyMembers.Count);

                return new Result<IEnumerable<FamilyMember>>
                {
                    Success = true,
                    Data = familyMembers,
                    Message = "Family members retrieved successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving family members for user. UserId: {UserId}", userId);
                return new Result<IEnumerable<FamilyMember>>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to retrieve family members for user.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<FamilyMember?>> GetByIdAsync(int id)
        {
            _logger.LogInformation("Retrieving family member by ID. FamilyMemberId: {FamilyMemberId}", id);

            try
            {
                if (id <= 0)
                {
                    _logger.LogWarning("Invalid family member ID provided. FamilyMemberId: {FamilyMemberId}", id);
                    return new Result<FamilyMember?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Invalid family member ID.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "ID must be greater than 0", ErrorCode = 400 } }
                    };
                }

                var familyMember = await _context.FamilyMembers.FindAsync(id);

                if (familyMember == null)
                {
                    _logger.LogWarning("Family member not found. FamilyMemberId: {FamilyMemberId}", id);
                    return new Result<FamilyMember?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Family member not found.",
                        StatusCode = "404",
                        Errors = new List<Errors> { new() { ErrorMessage = "Family member not found", ErrorCode = 404 } }
                    };
                }

                _logger.LogInformation("Family member retrieved successfully. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    id, familyMember.UserId, familyMember.Name, familyMember.Relationship);

                return new Result<FamilyMember?>
                {
                    Success = true,
                    Data = familyMember,
                    Message = "Family member retrieved successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving family member. FamilyMemberId: {FamilyMemberId}", id);
                return new Result<FamilyMember?>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to retrieve family member.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<bool>> DeleteAsync(int id)
        {
            _logger.LogInformation("Deleting family member. FamilyMemberId: {FamilyMemberId}", id);

            try
            {
                if (id <= 0)
                {
                    _logger.LogWarning("Invalid family member ID for deletion. FamilyMemberId: {FamilyMemberId}", id);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Invalid family member ID.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "ID must be greater than 0", ErrorCode = 400 } }
                    };
                }

                var existing = await _context.FamilyMembers.FindAsync(id);
                if (existing == null)
                {
                    _logger.LogWarning("Family member not found for deletion. FamilyMemberId: {FamilyMemberId}", id);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Family member not found.",
                        StatusCode = "404",
                        Errors = new List<Errors> { new() { ErrorMessage = "Family member not found", ErrorCode = 404 } }
                    };
                }

                _logger.LogDebug("Removing family member from database. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    id, existing.UserId, existing.Name, existing.Relationship);

                _context.FamilyMembers.Remove(existing);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Family member deleted successfully. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}", id, existing.UserId);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Family member deleted successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting family member. FamilyMemberId: {FamilyMemberId}", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to delete family member.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // GENERIC USER VALIDATION METHODS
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
                    Message = "Invalid userId format.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Invalid userId format", ErrorCode = 400 } }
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
                        Message = "Invalid userId. The specified user does not exist in the system.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "User not found", ErrorCode = 400 } }
                    };
                }

                _logger.LogDebug("User validation successful. UserId: {UserId}", userId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "User exists.",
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
                    Message = "Unable to validate userId due to system error.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // FIELD VALIDATION METHODS
        public Result<bool> ValidateName(string name)
        {
            _logger.LogDebug("Validating name. Name: {Name}", name);

            if (string.IsNullOrWhiteSpace(name))
            {
                _logger.LogWarning("Name validation failed - null or empty");
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Name is required.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Name is required", ErrorCode = 400 } }
                };
            }

            var trimmedName = name.Trim();
            
            if (trimmedName.Length < MinNameLength)
            {
                _logger.LogWarning("Name validation failed - too short. Name: {Name}, Length: {Length}, MinLength: {MinLength}", 
                    name, trimmedName.Length, MinNameLength);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Name must be at least {MinNameLength} characters long.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Name too short", ErrorCode = 400 } }
                };
            }

            if (trimmedName.Length > MaxNameLength)
            {
                _logger.LogWarning("Name validation failed - too long. Name: {Name}, Length: {Length}, MaxLength: {MaxLength}", 
                    name, trimmedName.Length, MaxNameLength);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Name cannot exceed {MaxNameLength} characters.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Name too long", ErrorCode = 400 } }
                };
            }

            if (!Regex.IsMatch(trimmedName, @"^[A-Za-z\s\.]+$"))
            {
                _logger.LogWarning("Name validation failed - invalid format. Name: {Name}", name);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Name can only contain letters, spaces, and periods.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Invalid name format", ErrorCode = 400 } }
                };
            }

            _logger.LogDebug("Name validation passed. Name: {Name}", name);
            return new Result<bool>
            {
                Success = true,
                Data = true,
                Message = "Name is valid.",
                StatusCode = "200"
            };
        }

        public Result<string> ValidateRelationship(string relationship)
        {
            _logger.LogDebug("Validating relationship. Relationship: {Relationship}", relationship);

            if (string.IsNullOrWhiteSpace(relationship))
            {
                _logger.LogWarning("Relationship validation failed - null or empty");
                return new Result<string>
                {
                    Success = false,
                    Data = null,
                    Message = "Relationship is required.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Relationship is required", ErrorCode = 400 } }
                };
            }

            var validatedRelationship = ValidateAndNormalizeRelationship(relationship.Trim());
            if (validatedRelationship == null)
            {
                var allowedRelationships = string.Join(", ", GetValidRelationships());
                _logger.LogWarning("Relationship validation failed - invalid type. Relationship: {Relationship}, AllowedTypes: {AllowedTypes}", 
                    relationship, allowedRelationships);
                return new Result<string>
                {
                    Success = false,
                    Data = null,
                    Message = $"Invalid relationship type. Allowed relationships: {allowedRelationships}",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Invalid relationship type", ErrorCode = 400 } }
                };
            }

            _logger.LogDebug("Relationship validation passed. OriginalRelationship: {OriginalRelationship}, NormalizedRelationship: {NormalizedRelationship}", 
                relationship, validatedRelationship);

            return new Result<string>
            {
                Success = true,
                Data = validatedRelationship,
                Message = "Relationship is valid.",
                StatusCode = "200"
            };
        }

        public Result<bool> ValidateDateOfBirth(DateOnly? dateOfBirth, string relationship, bool isDependent)
        {
            _logger.LogDebug("Validating date of birth. DateOfBirth: {DateOfBirth}, Relationship: {Relationship}, IsDependent: {IsDependent}", 
                dateOfBirth, relationship, isDependent);

            if (!dateOfBirth.HasValue)
            {
                _logger.LogDebug("Date of birth is optional, validation passed");
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Date of birth is optional.",
                    StatusCode = "200"
                };
            }

            var today = DateOnly.FromDateTime(DateTime.Today);
            
            // Check for future dates
            if (dateOfBirth.Value >= today)
            {
                _logger.LogWarning("Date of birth validation failed - future date. DateOfBirth: {DateOfBirth}, Today: {Today}", 
                    dateOfBirth.Value, today);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Date of birth cannot be today or in the future.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Invalid date of birth", ErrorCode = 400 } }
                };
            }

            // Check for excessively old dates
            if (dateOfBirth.Value < MinAllowedDate)
            {
                _logger.LogWarning("Date of birth validation failed - too old. DateOfBirth: {DateOfBirth}, MinAllowedDate: {MinAllowedDate}", 
                    dateOfBirth.Value, MinAllowedDate);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Date of birth cannot be before {MinAllowedDate:yyyy-MM-dd}.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Date too old", ErrorCode = 400 } }
                };
            }

            // Check for unrealistic ages
            var age = CalculateAge(dateOfBirth.Value, today);
            if (age > MaxAllowedAge)
            {
                _logger.LogWarning("Date of birth validation failed - age too high. DateOfBirth: {DateOfBirth}, Age: {Age}, MaxAllowedAge: {MaxAllowedAge}", 
                    dateOfBirth.Value, age, MaxAllowedAge);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Age cannot exceed {MaxAllowedAge} years. Calculated age: {age} years.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Age too high", ErrorCode = 400 } }
                };
            }

            // Minimum age check
            if (age < 0)
            {
                _logger.LogWarning("Date of birth validation failed - negative age. DateOfBirth: {DateOfBirth}, Age: {Age}", 
                    dateOfBirth.Value, age);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Invalid date of birth results in negative age.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Negative age", ErrorCode = 400 } }
                };
            }

            // NEW: Relationship-specific age validation
            var relationshipAgeValidation = ValidateRelationshipSpecificAge(dateOfBirth.Value, relationship, today);
            if (!relationshipAgeValidation.Success)
            {
                _logger.LogWarning("Relationship-specific age validation failed. DateOfBirth: {DateOfBirth}, Relationship: {Relationship}, Age: {Age}, Error: {Error}", 
                    dateOfBirth.Value, relationship, age, relationshipAgeValidation.Message);
                return relationshipAgeValidation;
            }

            _logger.LogDebug("Date of birth validation passed. DateOfBirth: {DateOfBirth}, Age: {Age}, IsDependent: {IsDependent}", 
                dateOfBirth.Value, age, isDependent);

            return new Result<bool>
            {
                Success = true,
                Data = true,
                Message = "Date of birth is valid.",
                StatusCode = "200"
            };
        }

        // NEW: Add this new method for relationship-specific age validation
        private Result<bool> ValidateRelationshipSpecificAge(DateOnly dateOfBirth, string relationship, DateOnly today)
        {
            var age = CalculateAge(dateOfBirth, today);
            
            // Define relationship-specific age requirements
            var relationshipAgeRequirements = new Dictionary<string, (int MinAge, string Description)>(StringComparer.OrdinalIgnoreCase)
            {
                { "Father", (30, "Father should be at least 30 years old") },
                { "Mother", (25, "Mother should be at least 25 years old") },
                { "Grandparent", (50, "Grandparent should be at least 50 years old") },
                { "Grandfather", (50, "Grandfather should be at least 50 years old") },
                { "Grandmother", (50, "Grandmother should be at least 50 years old") },
                { "Uncle", (25, "Uncle should be at least 25 years old") },
                { "Aunt", (25, "Aunt should be at least 25 years old") },
                { "Father-in-law", (30, "Father-in-law should be at least 30 years old") },
                { "Mother-in-law", (25, "Mother-in-law should be at least 25 years old") }
            };

            // Define relationship-specific maximum age requirements (for children and younger relatives)
            var relationshipMaxAgeRequirements = new Dictionary<string, (int MaxAge, string Description)>(StringComparer.OrdinalIgnoreCase)
            {
                { "Child", (25, "Child should not be older than 25 years") },
                { "Son", (25, "Son should not be older than 25 years") },
                { "Daughter", (25, "Daughter should not be older than 25 years") },
                { "Grandchild", (15, "Grandchild should not be older than 15 years") },
                { "Grandson", (15, "Grandson should not be older than 15 years") },
                { "Granddaughter", (15, "Granddaughter should not be older than 15 years") },
                { "Nephew", (20, "Nephew should not be older than 20 years") },
                { "Niece", (20, "Niece should not be older than 20 years") }
            };

            // Check minimum age requirements
            if (relationshipAgeRequirements.TryGetValue(relationship, out var minRequirement))
            {
                if (age < minRequirement.MinAge)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"{minRequirement.Description}. Current age: {age} years.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = $"Insufficient age for {relationship}", ErrorCode = 400 } }
                    };
                }
            }

            // Check maximum age requirements
            if (relationshipMaxAgeRequirements.TryGetValue(relationship, out var maxRequirement))
            {
                if (age > maxRequirement.MaxAge)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"{maxRequirement.Description}. Current age: {age} years.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = $"Age too high for {relationship}", ErrorCode = 400 } }
                    };
                }
            }

            return new Result<bool>
            {
                Success = true,
                Data = true,
                Message = "Relationship-specific age validation passed.",
                StatusCode = "200"
            };
        }

        // BUSINESS RULES VALIDATION METHODS
        public async Task<Result<bool>> ValidateBusinessRulesForCreateAsync(Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent)
        {
            _logger.LogInformation("Validating business rules for create. UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, DateOfBirth: {DateOfBirth}, IsDependent: {IsDependent}", 
                userId, name, relationship, dateOfBirth, isDependent);

            try
            {
                var existingResult = await GetByUserAsync(userId);
                if (!existingResult.Success)
                {
                    _logger.LogWarning("Failed to retrieve existing family members for validation. UserId: {UserId}, Error: {Error}", 
                        userId, existingResult.Message);
                    return existingResult.Data != null ? 
                        new Result<bool> { Success = false, Data = false, Message = existingResult.Message, StatusCode = existingResult.StatusCode, Errors = existingResult.Errors } :
                        new Result<bool> { Success = false, Data = false, Message = "Failed to validate business rules.", StatusCode = "500" };
                }

                var existing = existingResult.Data ?? Enumerable.Empty<FamilyMember>();

                _logger.LogDebug("Business rules validation started. UserId: {UserId}, ExistingCount: {ExistingCount}, MaxFamilyMembers: {MaxFamilyMembers}", 
                    userId, existing.Count(), MaxFamilyMembersPerUser);

                // Check family member limits
                if (existing.Count() >= MaxFamilyMembersPerUser)
                {
                    _logger.LogWarning("Maximum family member limit exceeded. UserId: {UserId}, CurrentCount: {CurrentCount}, MaxLimit: {MaxLimit}", 
                        userId, existing.Count(), MaxFamilyMembersPerUser);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"Maximum family member limit ({MaxFamilyMembersPerUser}) reached for this user.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Family member limit exceeded", ErrorCode = 400 } }
                    };
                }

                // Check dependent limits
                if (isDependent)
                {
                    var dependentCount = existing.Count(f => f.IsDependent);
                    if (dependentCount >= MaxDependentsPerUser)
                    {
                        _logger.LogWarning("Maximum dependent limit exceeded. UserId: {UserId}, CurrentDependentCount: {CurrentDependentCount}, MaxDependentLimit: {MaxDependentLimit}", 
                            userId, dependentCount, MaxDependentsPerUser);
                        return new Result<bool>
                        {
                            Success = false,
                            Data = false,
                            Message = $"Maximum dependent limit ({MaxDependentsPerUser}) reached for this user.",
                            StatusCode = "400",
                            Errors = new List<Errors> { new() { ErrorMessage = "Dependent limit exceeded", ErrorCode = 400 } }
                        };
                    }
                }

                // Check for duplicates
                var duplicateCheck = CheckForDuplicates(existing, name.Trim(), relationship, dateOfBirth);
                if (!duplicateCheck.IsValid)
                {
                    _logger.LogWarning("Duplicate family member found. UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, Error: {Error}", 
                        userId, name, relationship, duplicateCheck.ErrorMessage);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = duplicateCheck.ErrorMessage,
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Duplicate family member", ErrorCode = 400 } }
                    };
                }

                _logger.LogInformation("Business rules validation passed for create. UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    userId, name, relationship);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Business rules validation passed.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating business rules for create. UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    userId, name, relationship);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to validate business rules.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<bool>> ValidateBusinessRulesForUpdateAsync(int id, Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent)
        {
            _logger.LogInformation("Validating business rules for update. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, DateOfBirth: {DateOfBirth}, IsDependent: {IsDependent}", 
                id, userId, name, relationship, dateOfBirth, isDependent);

            try
            {
                var existingResult = await GetByUserAsync(userId);
                if (!existingResult.Success)
                {
                    _logger.LogWarning("Failed to retrieve existing family members for update validation. UserId: {UserId}, Error: {Error}", 
                        userId, existingResult.Message);
                    return new Result<bool> { Success = false, Data = false, Message = existingResult.Message, StatusCode = existingResult.StatusCode, Errors = existingResult.Errors };
                }

                var existing = existingResult.Data ?? Enumerable.Empty<FamilyMember>();
                var otherMembers = existing.Where(f => f.Id != id);

                _logger.LogDebug("Update business rules validation started. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, OtherMembersCount: {OtherMembersCount}", 
                    id, userId, otherMembers.Count());

                // Check for duplicates (excluding current record)
                var duplicateCheck = CheckForDuplicates(otherMembers, name.Trim(), relationship, dateOfBirth);
                if (!duplicateCheck.IsValid)
                {
                    _logger.LogWarning("Duplicate family member found in update. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, Error: {Error}", 
                        id, userId, name, relationship, duplicateCheck.ErrorMessage);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = duplicateCheck.ErrorMessage,
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Duplicate family member", ErrorCode = 400 } }
                    };
                }

                _logger.LogInformation("Business rules validation passed for update. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    id, userId, name, relationship);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Business rules validation passed.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating business rules for update. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    id, userId, name, relationship);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to validate business rules.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // COMPREHENSIVE VALIDATION METHODS
        public async Task<Result<bool>> ValidateCreateRequestAsync(Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent)
        {
            _logger.LogInformation("Starting comprehensive validation for create request. UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, DateOfBirth: {DateOfBirth}, IsDependent: {IsDependent}", 
                userId, name, relationship, dateOfBirth, isDependent);

            // User existence validation
            var userValidation = await ValidateUserExistsAsync(userId);
            if (!userValidation.Success)
            {
                _logger.LogWarning("User validation failed in create request. UserId: {UserId}", userId);
                return userValidation;
            }

            // Name validation
            var nameValidation = ValidateName(name);
            if (!nameValidation.Success)
            {
                _logger.LogWarning("Name validation failed in create request. Name: {Name}", name);
                return nameValidation;
            }

            // Relationship validation
            var relationshipValidation = ValidateRelationship(relationship);
            if (!relationshipValidation.Success)
            {
                _logger.LogWarning("Relationship validation failed in create request. Relationship: {Relationship}", relationship);
                return new Result<bool> { Success = false, Data = false, Message = relationshipValidation.Message, StatusCode = relationshipValidation.StatusCode, Errors = relationshipValidation.Errors };
            }

            // Date of birth validation
            var dateValidation = ValidateDateOfBirth(dateOfBirth, relationshipValidation.Data!, isDependent);
            if (!dateValidation.Success)
            {
                _logger.LogWarning("Date of birth validation failed in create request. DateOfBirth: {DateOfBirth}, Relationship: {Relationship}, IsDependent: {IsDependent}", 
                    dateOfBirth, relationshipValidation.Data, isDependent);
                return dateValidation;
            }

            // Business rules validation
            var businessRulesValidation = await ValidateBusinessRulesForCreateAsync(userId, name, relationshipValidation.Data!, dateOfBirth, isDependent);
            if (!businessRulesValidation.Success)
            {
                _logger.LogWarning("Business rules validation failed in create request. UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    userId, name, relationshipValidation.Data);
                return businessRulesValidation;
            }

            _logger.LogInformation("All validations passed for create request. UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                userId, name, relationshipValidation.Data);

            return new Result<bool>
            {
                Success = true,
                Data = true,
                Message = "All validations passed.",
                StatusCode = "200"
            };
        }

        public async Task<Result<bool>> ValidateUpdateRequestAsync(int id, Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent, Guid? originalUserId = null)
        {
            _logger.LogInformation("Starting comprehensive validation for update request. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, DateOfBirth: {DateOfBirth}, IsDependent: {IsDependent}, OriginalUserId: {OriginalUserId}", 
                id, userId, name, relationship, dateOfBirth, isDependent, originalUserId);

            // If userId is being changed, validate the new user exists
            if (originalUserId.HasValue && originalUserId.Value != userId)
            {
                _logger.LogDebug("UserId change detected, validating new user. OriginalUserId: {OriginalUserId}, NewUserId: {NewUserId}", 
                    originalUserId.Value, userId);
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.Success)
                {
                    _logger.LogWarning("New user validation failed in update request. NewUserId: {NewUserId}", userId);
                    return userValidation;
                }
            }

            // Name validation
            var nameValidation = ValidateName(name);
            if (!nameValidation.Success)
            {
                _logger.LogWarning("Name validation failed in update request. FamilyMemberId: {FamilyMemberId}, Name: {Name}", id, name);
                return nameValidation;
            }

            // Relationship validation
            var relationshipValidation = ValidateRelationship(relationship);
            if (!relationshipValidation.Success)
            {
                _logger.LogWarning("Relationship validation failed in update request. FamilyMemberId: {FamilyMemberId}, Relationship: {Relationship}", id, relationship);
                return new Result<bool> { Success = false, Data = false, Message = relationshipValidation.Message, StatusCode = relationshipValidation.StatusCode, Errors = relationshipValidation.Errors };
            }

            // Date of birth validation
            var dateValidation = ValidateDateOfBirth(dateOfBirth, relationshipValidation.Data!, isDependent);
            if (!dateValidation.Success)
            {
                _logger.LogWarning("Date of birth validation failed in update request. FamilyMemberId: {FamilyMemberId}, DateOfBirth: {DateOfBirth}, Relationship: {Relationship}, IsDependent: {IsDependent}", 
                    id, dateOfBirth, relationshipValidation.Data, isDependent);
                return dateValidation;
            }

            // Business rules validation
            var businessRulesValidation = await ValidateBusinessRulesForUpdateAsync(id, userId, name, relationshipValidation.Data!, dateOfBirth, isDependent);
            if (!businessRulesValidation.Success)
            {
                _logger.LogWarning("Business rules validation failed in update request. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    id, userId, name, relationshipValidation.Data);
                return businessRulesValidation;
            }

            _logger.LogInformation("All validations passed for update request. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                id, userId, name, relationshipValidation.Data);

            return new Result<bool>
            {
                Success = true,
                Data = true,
                Message = "All validations passed.",
                StatusCode = "200"
            };
        }

        // COMPREHENSIVE CRUD METHODS
        public async Task<Result<FamilyMember>> CreateFamilyMemberAsync(Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting family member creation. OperationId: {OperationId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, DateOfBirth: {DateOfBirth}, IsDependent: {IsDependent}", 
                operationId, userId, name, relationship, dateOfBirth, isDependent);

            // Comprehensive validation
            var validation = await ValidateCreateRequestAsync(userId, name, relationship, dateOfBirth, isDependent);
            if (!validation.Success)
            {
                _logger.LogWarning("Create validation failed. OperationId: {OperationId}, UserId: {UserId}, Error: {Error}", 
                    operationId, userId, validation.Message);
                return new Result<FamilyMember> { Success = false, Data = null, Message = validation.Message, StatusCode = validation.StatusCode, Errors = validation.Errors };
            }

            try
            {
                // Get normalized relationship
                var relationshipValidation = ValidateRelationship(relationship);
                var normalizedRelationship = relationshipValidation.Data!;

                _logger.LogDebug("Creating family member entity. OperationId: {OperationId}, NormalizedRelationship: {NormalizedRelationship}", 
                    operationId, normalizedRelationship);

                var entity = new FamilyMember
                {
                    Id = 0,
                    UserId = userId,
                    Name = name.Trim(),
                    Relationship = normalizedRelationship,
                    DateOfBirth = dateOfBirth,
                    IsDependent = isDependent
                };

                await _context.FamilyMembers.AddAsync(entity);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Family member created successfully. OperationId: {OperationId}, FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    operationId, entity.Id, userId, name, normalizedRelationship);

                return new Result<FamilyMember>
                {
                    Success = true,
                    Data = entity,
                    Message = "Family member created successfully.",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating family member. OperationId: {OperationId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    operationId, userId, name, relationship);
                return new Result<FamilyMember>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to create family member.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<FamilyMember>> UpdateFamilyMemberAsync(int id, Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting family member update. OperationId: {OperationId}, FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}, DateOfBirth: {DateOfBirth}, IsDependent: {IsDependent}", 
                operationId, id, userId, name, relationship, dateOfBirth, isDependent);

            try
            {
                var existingResult = await GetByIdAsync(id);
                if (!existingResult.Success || existingResult.Data == null)
                {
                    _logger.LogWarning("Family member not found for update. OperationId: {OperationId}, FamilyMemberId: {FamilyMemberId}", 
                        operationId, id);
                    return new Result<FamilyMember> { Success = false, Data = null, Message = "Family member not found.", StatusCode = "404", Errors = new List<Errors> { new() { ErrorMessage = "Family member not found", ErrorCode = 404 } } };
                }

                var existing = existingResult.Data;

                _logger.LogDebug("Updating family member properties. OperationId: {OperationId}, FamilyMemberId: {FamilyMemberId}, OldName: {OldName}, NewName: {NewName}, OldRelationship: {OldRelationship}, NewRelationship: {NewRelationship}, OldUserId: {OldUserId}, NewUserId: {NewUserId}", 
                    operationId, id, existing.Name, name, existing.Relationship, relationship, existing.UserId, userId);

                // Comprehensive validation
                var validation = await ValidateUpdateRequestAsync(id, userId, name, relationship, dateOfBirth, isDependent, existing.UserId);
                if (!validation.Success)
                {
                    _logger.LogWarning("Update validation failed. OperationId: {OperationId}, FamilyMemberId: {FamilyMemberId}, Error: {Error}", 
                        operationId, id, validation.Message);
                    return new Result<FamilyMember> { Success = false, Data = null, Message = validation.Message, StatusCode = validation.StatusCode, Errors = validation.Errors };
                }

                // Get normalized relationship
                var relationshipValidation = ValidateRelationship(relationship);
                var normalizedRelationship = relationshipValidation.Data!;

                existing.UserId = userId;
                existing.Name = name.Trim();
                existing.Relationship = normalizedRelationship;
                existing.DateOfBirth = dateOfBirth;
                existing.IsDependent = isDependent;

                await _context.SaveChangesAsync();

                _logger.LogInformation("Family member updated successfully. OperationId: {OperationId}, FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    operationId, id, userId, name, normalizedRelationship);

                return new Result<FamilyMember>
                {
                    Success = true,
                    Data = existing,
                    Message = "Family member updated successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating family member. OperationId: {OperationId}, FamilyMemberId: {FamilyMemberId}, UserId: {UserId}, Name: {Name}, Relationship: {Relationship}", 
                    operationId, id, userId, name, relationship);
                return new Result<FamilyMember>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to update family member.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // LEGACY METHODS (for backward compatibility)
        [Obsolete("Use CreateFamilyMemberAsync instead")]
        public async Task<FamilyMember> AddAsync(FamilyMember member)
        {
            _logger.LogWarning("Using obsolete AddAsync method. Consider using CreateFamilyMemberAsync instead. UserId: {UserId}, Name: {Name}", 
                member.UserId, member.Name);
            
            await _context.FamilyMembers.AddAsync(member);
            await _context.SaveChangesAsync();
            return member;
        }

        [Obsolete("Use UpdateFamilyMemberAsync instead")]
        public async Task<FamilyMember?> UpdateAsync(FamilyMember member)
        {
            _logger.LogWarning("Using obsolete UpdateAsync method. Consider using UpdateFamilyMemberAsync instead. FamilyMemberId: {FamilyMemberId}, UserId: {UserId}", 
                member.Id, member.UserId);
            
            var existing = await _context.FamilyMembers.FindAsync(member.Id);
            if (existing == null) return null;

            _context.Entry(existing).CurrentValues.SetValues(member);
            await _context.SaveChangesAsync();
            return existing;
        }

        // STATISTICS AND UTILITY METHODS
        public async Task<Result<object>> GetUserStatsAsync(Guid userId)
        {
            _logger.LogInformation("Getting user statistics. UserId: {UserId}", userId);

            var userValidation = await ValidateUserExistsAsync(userId);
            if (!userValidation.Success)
            {
                _logger.LogWarning("User validation failed for stats. UserId: {UserId}, Error: {Error}", userId, userValidation.Message);
                return new Result<object> { Success = false, Data = null, Message = userValidation.Message, StatusCode = userValidation.StatusCode, Errors = userValidation.Errors };
            }

            try
            {
                var familyMembersResult = await GetByUserAsync(userId);
                if (!familyMembersResult.Success)
                {
                    _logger.LogWarning("Failed to retrieve family members for stats. UserId: {UserId}, Error: {Error}", userId, familyMembersResult.Message);
                    return new Result<object> { Success = false, Data = null, Message = familyMembersResult.Message, StatusCode = familyMembersResult.StatusCode, Errors = familyMembersResult.Errors };
                }

                var familyMembers = familyMembersResult.Data ?? Enumerable.Empty<FamilyMember>();
                var dependents = familyMembers.Where(f => f.IsDependent);

                var stats = new
                {
                    UserId = userId,
                    TotalFamilyMembers = familyMembers.Count(),
                    MaxFamilyMembers = MaxFamilyMembersPerUser,
                    RemainingSlots = Math.Max(0, MaxFamilyMembersPerUser - familyMembers.Count()),
                    TotalDependents = dependents.Count(),
                    MaxDependents = MaxDependentsPerUser,
                    RemainingDependentSlots = Math.Max(0, MaxDependentsPerUser - dependents.Count()),
                    CanAddMore = familyMembers.Count() < MaxFamilyMembersPerUser,
                    CanAddDependents = dependents.Count() < MaxDependentsPerUser,
                    RelationshipBreakdown = familyMembers
                        .GroupBy(f => f.Relationship)
                        .Select(g => new { Relationship = g.Key, Count = g.Count() })
                        .ToList()
                };

                _logger.LogInformation("User statistics retrieved successfully. UserId: {UserId}, TotalFamilyMembers: {TotalFamilyMembers}, TotalDependents: {TotalDependents}, RemainingSlots: {RemainingSlots}", 
                    userId, stats.TotalFamilyMembers, stats.TotalDependents, stats.RemainingSlots);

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
                    Message = "Failed to retrieve user statistics.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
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
                    DateValidation = new
                    {
                        MinAllowedDate = MinAllowedDate.ToString("yyyy-MM-dd"),
                        MaxAllowedAge = MaxAllowedAge,
                        FutureNotAllowed = true
                    },
                    Limits = new
                    {
                        MaxFamilyMembersPerUser = MaxFamilyMembersPerUser,
                        MaxDependentsPerUser = MaxDependentsPerUser,
                        MinNameLength = MinNameLength,
                        MaxNameLength = MaxNameLength
                    },
                    AllowedRelationships = GetValidRelationships()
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
                    Message = "Failed to retrieve validation rules.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // HELPER METHODS
        private static int CalculateAge(DateOnly birthDate, DateOnly currentDate)
        {
            var age = currentDate.Year - birthDate.Year;
            
            if (currentDate.Month < birthDate.Month || 
                (currentDate.Month == birthDate.Month && currentDate.Day < birthDate.Day))
            {
                age--;
            }
            
            return age;
        }

        private static string? ValidateAndNormalizeRelationship(string relationship)
        {
            var allowedRelationships = GetValidRelationships();
            
            // Direct match
            if (allowedRelationships.Contains(relationship, StringComparer.OrdinalIgnoreCase))
                return ToTitleCase(relationship);

            // Common variations mapping
            var relationshipMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "mom", "Mother" }, { "dad", "Father" },
                { "wife", "Spouse" }, { "husband", "Spouse" },
                { "son", "Son" }, { "daughter", "Daughter" },
                { "grandson", "Grandchild" }, { "granddaughter", "Grandchild" },
                { "grandfather", "Grandparent" }, { "grandmother", "Grandparent" },
                { "bro", "Brother" }, { "sis", "Sister" }
            };

            return relationshipMappings.TryGetValue(relationship, out var mapped) ? mapped : null;
        }

        private static string[] GetValidRelationships()
        {
            return new[]
            {
                "Spouse", "Father", "Mother", "Child","Son","Daughter", "Brother", "Sister",
                "Grandparent", "Grandchild", "Uncle", "Aunt", "Cousin",
                "Nephew", "Niece", "Father-in-law", "Mother-in-law",
                "Brother-in-law", "Sister-in-law", "Guardian", "Other"
            };
        }

        private static (bool IsValid, string ErrorMessage) CheckForDuplicates(
            IEnumerable<FamilyMember> existingMembers,
            string name,
            string relationship,
            DateOnly? dateOfBirth)
        {
            var duplicateName = existingMembers.FirstOrDefault(f =>
                f.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                f.Relationship.Equals(relationship, StringComparison.OrdinalIgnoreCase));

            if (duplicateName != null)
                return (false, $"A family member with name '{name}' and relationship '{relationship}' already exists.");

            if (dateOfBirth.HasValue)
            {
                var duplicateDetails = existingMembers.FirstOrDefault(f =>
                    f.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                    f.DateOfBirth == dateOfBirth.Value);

                if (duplicateDetails != null)
                    return (false, $"A family member with name '{name}' and the same date of birth already exists.");
            }

            return (true, string.Empty);
        }

        private static string ToTitleCase(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return input;

            var words = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
            {
                if (words[i].Length > 0)
                {
                    words[i] = char.ToUpper(words[i][0]) + 
                              (words[i].Length > 1 ? words[i][1..].ToLower() : "");
                }
            }
            return string.Join(" ", words);
        }
    }
}