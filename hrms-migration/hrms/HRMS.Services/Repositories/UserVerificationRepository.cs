using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.DTO.UserVerifyDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.EmailService;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace HRMS.Services.Repositories
{
    public class UserVerificationRepository : IUserVerificationRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly IGenericUserClientRepository _client;
        private readonly ILogger<UserVerificationRepository> _logger;
        private readonly SendMissingInfoNotification _sendMissingInfoNotification;
        private readonly IMemoryCache _cache;

        public UserVerificationRepository(
            ApplicationDbContext context,
            IGenericUserClientRepository client,
            ILogger<UserVerificationRepository> logger,
            SendMissingInfoNotification sendMissingInfoNotification,
            IMemoryCache cache)
        {
            _context = context;
            _client = client;
            _logger = logger;
            _sendMissingInfoNotification = sendMissingInfoNotification;
            _cache = cache;
        }

        public async Task<Result<IEnumerable<UserVerificationDetailsDto>>> GetUserVerificationDetailsAsync(
        int schoolId, CancellationToken cancellationToken)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            _logger.LogInformation("Retrieving user verification details for SchoolId: {SchoolId}", schoolId);

            try
            {
                var apiStopwatch = System.Diagnostics.Stopwatch.StartNew();

                // Use cache to avoid slow external API calls (10 second cache)
                var cacheKey = $"Users_School_{schoolId}";
                var usersResult = await _cache.GetOrCreateAsync(cacheKey, async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10);
                    entry.Priority = CacheItemPriority.High;
                    return await GetUsersInformations(schoolId, _client);
                });

                apiStopwatch.Stop();
                _logger.LogInformation("External API call took {ApiMs}ms for SchoolId: {SchoolId}",
                    apiStopwatch.ElapsedMilliseconds, schoolId);

                if (usersResult == null || !usersResult.Success || usersResult.Data == null || usersResult.Data.Count == 0)
                {
                    return new Result<IEnumerable<UserVerificationDetailsDto>>
                    {
                        Success = true,
                        Message = "No users found for this school",
                        Data = new List<UserVerificationDetailsDto>(),
                        StatusCode = "200"
                    };
                }

                // Filter and extract user IDs in one pass
                var users = new List<UserResponse>(usersResult.Data.Count);
                var userIds = new List<Guid>(usersResult.Data.Count);

                foreach (var user in usersResult.Data)
                {
                    if (user.Id.HasValue && (user.Status == UserStatus.Onboarding || user.Status == UserStatus.Active))
                    {
                        users.Add(user);
                        userIds.Add(user.Id.Value);
                    }
                }

                if (users.Count == 0)
                {
                    return new Result<IEnumerable<UserVerificationDetailsDto>>
                    {
                        Success = true,
                        Message = "No active or onboarding users found for this school",
                        Data = new List<UserVerificationDetailsDto>(),
                        StatusCode = "200"
                    };
                }


                // Fetch all required data sequentially to avoid DbContext concurrency issues
                var dbStopwatch = System.Diagnostics.Stopwatch.StartNew();

                var verificationStatuses = await _context.VerificationStatuses
                    .AsNoTracking()
                    .Where(vs => userIds.Contains(vs.UserId))
                    .ToListAsync(cancellationToken);
                _logger.LogInformation("VerificationStatuses query: {Ms}ms", dbStopwatch.ElapsedMilliseconds);

                dbStopwatch.Restart();
                var idProofs = await _context.IdProofs
                    .AsNoTracking()
                    .Where(ip => userIds.Contains(ip.UserId))
                    .Select(ip => new AnonIdProof(
                        ip.UserId,
                        ip.DocumentType,
                        ip.DocumentNumber,
                        ip.FilePath,
                        ip.IsVerified,
                        ip.UseAsCurrentAddressProof,
                        ip.UseAsPermanentAddressProof,
                        ip.UseAsDateOfBirthProof
                    ))
                    .ToListAsync(cancellationToken);
                _logger.LogInformation("IdProofs query: {Ms}ms", dbStopwatch.ElapsedMilliseconds);

                dbStopwatch.Restart();
                var emergencyContacts = await _context.EmergencyContacts
                    .AsNoTracking()
                    .Where(ec => userIds.Contains(ec.UserId))
                    .ToListAsync(cancellationToken);
                _logger.LogInformation("EmergencyContacts query: {Ms}ms", dbStopwatch.ElapsedMilliseconds);

                dbStopwatch.Restart();
                var educationalQualifications = await _context.EducationalQualifications
                    .AsNoTracking()
                    .Where(eq => userIds.Contains(eq.UserId))
                    .ToListAsync(cancellationToken);
                _logger.LogInformation("EducationalQualifications query: {Ms}ms", dbStopwatch.ElapsedMilliseconds);

                // Pre-build all lookups efficiently
                dbStopwatch.Restart();
                var verificationsByUser = new Dictionary<Guid, Dictionary<string, VerificationStatus>>(users.Count);
                foreach (var vs in verificationStatuses)
                {
                    if (!verificationsByUser.TryGetValue(vs.UserId, out var userDict))
                    {
                        userDict = new Dictionary<string, VerificationStatus>(12);
                        verificationsByUser[vs.UserId] = userDict;
                    }
                    userDict[vs.FieldName] = vs;
                }

                var idProofsByUser = new Dictionary<Guid, List<AnonIdProof>>(users.Count);
                foreach (var proof in idProofs)
                {
                    if (!idProofsByUser.TryGetValue(proof.UserId, out var proofList))
                    {
                        proofList = new List<AnonIdProof>(4);
                        idProofsByUser[proof.UserId] = proofList;
                    }
                    proofList.Add(proof);
                }

                var emergencyContactsByUser = new Dictionary<Guid, List<EmergencyContactDto>>(users.Count);
                foreach (var ec in emergencyContacts)
                {
                    if (!emergencyContactsByUser.TryGetValue(ec.UserId, out var contactList))
                    {
                        contactList = new List<EmergencyContactDto>(2);
                        emergencyContactsByUser[ec.UserId] = contactList;
                    }
                    contactList.Add(new EmergencyContactDto
                    {
                        Name = ec.Name,
                        Relationship = ec.Relationship,
                        PhoneNumber = ec.PhoneNumber,
                        AlternatePhoneNumber = ec.AlternatePhoneNumber,
                        IsPrimary = ec.IsPrimary
                    });
                }

                var educationByUser = new Dictionary<Guid, List<EducationDto>>(users.Count);
                foreach (var eq in educationalQualifications)
                {
                    if (!educationByUser.TryGetValue(eq.UserId, out var eduList))
                    {
                        eduList = new List<EducationDto>(2);
                        educationByUser[eq.UserId] = eduList;
                    }
                    eduList.Add(new EducationDto
                    {
                        Qualification = eq.Qualification.ToString(),
                        Specialization = eq.Specialization,
                        Institution = eq.Institution,
                        CompletionDate = eq.CompletionDate?.ToDateTime(TimeOnly.MinValue),
                        Percentage = eq.Percentage
                    });
                }

                var verifiableFields = GetVerifiableFieldsOptimized();
                _logger.LogInformation("Dictionary building: {Ms}ms", dbStopwatch.ElapsedMilliseconds);

                // Build DTOs
                dbStopwatch.Restart();
                var verificationDetails = new List<UserVerificationDetailsDto>(users.Count);

                foreach (var user in users)
                {
                    var userId = user.Id!.Value;

                    idProofsByUser.TryGetValue(userId, out var userProofs);
                    verificationsByUser.TryGetValue(userId, out var verificationLookup);

                    // Pre-allocate lists and filter proofs once
                    List<string>? dobProofs = null;
                    List<string>? permAddressProofs = null;
                    List<string>? currAddressProofs = null;
                    string? panNumber = null;
                    List<string>? panProofPaths = null;

                    if (userProofs != null)
                    {
                        foreach (var proof in userProofs)
                        {
                            if (proof.UseAsDateOfBirthProof)
                            {
                                dobProofs ??= new List<string>(2);
                                dobProofs.Add(proof.FilePath);
                            }
                            if (proof.UseAsPermanentAddressProof)
                            {
                                permAddressProofs ??= new List<string>(2);
                                permAddressProofs.Add(proof.FilePath);
                            }
                            if (proof.UseAsCurrentAddressProof)
                            {
                                currAddressProofs ??= new List<string>(2);
                                currAddressProofs.Add(proof.FilePath);
                            }
                            if (proof.DocumentType == "Pan Card")
                            {
                                panNumber ??= proof.DocumentNumber;
                                panProofPaths ??= new List<string>(1);
                                panProofPaths.Add(proof.FilePath);
                            }
                        }
                    }

                    // Build verification status dict
                    var verificationStatusDict = new Dictionary<string, FieldVerificationStatus>(verifiableFields.Count);
                    var verifiedCount = 0;

                    foreach (var field in verifiableFields)
                    {
                        if (verificationLookup != null && verificationLookup.TryGetValue(field, out var verification))
                        {
                            verificationStatusDict[field] = new FieldVerificationStatus
                            {
                                IsVerified = verification.IsVerified,
                                VerifiedDate = verification.VerifiedDate,
                                VerifiedByAdminId = verification.VerifiedByAdminId?.ToString(),
                                VerifiedByAdminName = null,
                                VerificationNotes = null
                            };
                            if (verification.IsVerified) verifiedCount++;
                        }
                        else
                        {
                            verificationStatusDict[field] = new FieldVerificationStatus();
                        }
                    }

                    var completionPercentage = Math.Round((decimal)verifiedCount / verifiableFields.Count * 100, 2);

                    // Build full name efficiently
                    var fullName = !string.IsNullOrWhiteSpace(user.MiddleName)
                        ? $"{user.FirstName} {user.MiddleName} {user.LastName}".Trim()
                        : $"{user.FirstName} {user.LastName}".Trim();

                    verificationDetails.Add(new UserVerificationDetailsDto
                    {
                        UserId = userId.ToString(),
                        EmployeeName = fullName,
                        Email = user.Email,
                        PhoneNumber = user.PhoneNumber,
                        EmployeeId = user.employeeId,
                        DateOfBirth = new DateOfBirthWithIdProofs
                        {
                            DOB = user.DOB,
                            IdProofs = dobProofs
                        },
                        PanNumber = new PanCardWithIdProofs
                        {
                            PanNumber = panNumber,
                            IdProofs = panProofPaths
                        },
                        PermanentAddress = new PermanentAddressWithIdProofs
                        {
                            PermanentAddress = user.Address,
                            IdProofs = permAddressProofs
                        },
                        CurrentAddress = new CurrentAddressWithIdProofs
                        {
                            CurrentAddress = user.Address,
                            IdProofs = currAddressProofs
                        },
                        AlternatePhoneNumber = user.AlternatePhoneNumber,
                        BloodGroup = user.BloodGroup,
                        MaritalStatus = user.MaritalStatus,
                        Education = educationByUser.GetValueOrDefault(userId),
                        EmergencyContacts = emergencyContactsByUser.GetValueOrDefault(userId),
                        VerificationStatuses = verificationStatusDict,
                        VerificationCompletionPercentage = completionPercentage,
                        ProfileImageName = user.ProfileImageName,
                        SchoolId = user.SchoolId ?? 0,
                        Status = user.Status?.ToString()
                    });
                }

                stopwatch.Stop();
                _logger.LogInformation("DTO building: {DtoMs}ms | Total: {Count} users in {ElapsedMs}ms for SchoolId: {SchoolId}",
                    dbStopwatch.ElapsedMilliseconds, verificationDetails.Count, stopwatch.ElapsedMilliseconds, schoolId);

                return new Result<IEnumerable<UserVerificationDetailsDto>>
                {
                    Success = true,
                    Message = "Retrieved verification details for users successfully",
                    Data = verificationDetails,
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex, "Error fetching user verification details for school {SchoolId} after {ElapsedMs}ms",
                    schoolId, stopwatch.ElapsedMilliseconds);
                return new Result<IEnumerable<UserVerificationDetailsDto>>
                {
                    Success = false,
                    Message = "Error fetching user verification details",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message } },
                    StatusCode = "500"
                };
            }
            finally
            {
                if (stopwatch.IsRunning) stopwatch.Stop();
            }
        }


        public async Task<Result<NotifyMissingInfoResult>> NotifyUsersWithMissingProfileDataAsync(NotifyMissingInfoRequest request, string adminId, CancellationToken cancellationToken)
        {
            _logger.LogInformation("NotifyMissingProfileData: SchoolId={SchoolId}, AdminId={AdminId}, UserCount={Count}",
                request?.SchoolId, adminId, request?.UserIds?.Count ?? 0);

            if (request == null || request.UserIds == null || request.UserIds.Count == 0)
            {
                return new Result<NotifyMissingInfoResult>
                {
                    Success = false,
                    Message = "No user IDs provided",
                    StatusCode = "400"
                };
            }

            //Todo update the school checking api that the request user is have the same school id
            // Check if school exists - API returns boolean
            var schoolExistsResult = await _client.GetAsync<Result<bool>>($"{ApiConstants.CheckSchoolExists}/{request.SchoolId}");
            if (schoolExistsResult == null || !schoolExistsResult.Success || !schoolExistsResult.Data)
            {
                return new Result<NotifyMissingInfoResult>
                {
                    Success = false,
                    Message = "School not found",
                    StatusCode = "404"
                };
            }

            // Use cache to avoid slow external API calls (10 second cache)
            var cacheKey = $"Users_School_{request.SchoolId}";
            var usersResult = await _cache.GetOrCreateAsync(cacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10);
                entry.Priority = CacheItemPriority.High;
                return await GetUsersInformations(request.SchoolId, _client);
            });

            if (usersResult == null || !usersResult.Success || usersResult.Data == null || usersResult.Data.Count == 0)
            {
                return new Result<NotifyMissingInfoResult>
                {
                    Success = true,
                    Message = "No users found for this school",
                    Data = new NotifyMissingInfoResult(),
                    StatusCode = "200"
                };
            }

            var requestedUserIds = request.UserIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => Guid.Parse(id.Trim()))
                .Distinct()
                .ToList();

            var users = usersResult.Data
                .Where(u => u.Id.HasValue
                    && requestedUserIds.Contains(u.Id.Value)
                    && (u.Status == UserStatus.Onboarding || u.Status == UserStatus.Active))
                .ToList();

            if (users.Count == 0)
            {
                return new Result<NotifyMissingInfoResult>
                {
                    Success = true,
                    Message = "No matching users found to notify",
                    Data = new NotifyMissingInfoResult(),
                    StatusCode = "200"
                };
            }

            var presenceChecks = new Dictionary<string, Func<UserResponse, bool>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Email"] = u => !string.IsNullOrWhiteSpace(u.Email),
                ["PhoneNumber"] = u => !string.IsNullOrWhiteSpace(u.PhoneNumber),
                ["AlternatePhoneNumber"] = u => !string.IsNullOrWhiteSpace(u.AlternatePhoneNumber),
                ["DateOfBirth"] = u => u.DOB.HasValue,
                ["PermanentAddress"] = u => !string.IsNullOrWhiteSpace(u.Address),
                ["CurrentAddress"] = u => !string.IsNullOrWhiteSpace(u.Address),
                ["MaritalStatus"] = u => !string.IsNullOrWhiteSpace(u.MaritalStatus)
            };

            // Get ALL verifiable fields that need to be checked
            var allVerifiableFields = GetVerifiableFieldsOptimized();

            // Get verification statuses for all users to check if they have unverified fields
            var allUserIds = users.Where(u => u.Id.HasValue).Select(u => u.Id!.Value).ToList();
            var verificationStatuses = await _context.VerificationStatuses
                .AsNoTracking()
                .Where(vs => allUserIds.Contains(vs.UserId))
                .ToListAsync(cancellationToken);

            var verificationByUser = verificationStatuses
                .GroupBy(vs => vs.UserId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var result = new NotifyMissingInfoResult { Attempted = users.Count };

            foreach (var u in users)
            {
                try
                {
                    var userId = u.Id!.Value;
                    
                    // Check if user has any missing profile data (based on presence)
                    var hasMissingData = presenceChecks.Values.Any(check => !check(u));
                    
                    // Check if user has any unverified fields
                    // A field is considered unverified if:
                    // 1. No verification record exists for it, OR
                    // 2. A verification record exists but IsVerified = false
                    var hasUnverifiedFields = false;
                    
                    if (verificationByUser.TryGetValue(userId, out var userVerifications))
                    {
                        // Create a lookup of verified fields
                        var verifiedFieldsLookup = userVerifications
                            .Where(v => v.IsVerified)
                            .Select(v => v.FieldName)
                            .ToHashSet(StringComparer.OrdinalIgnoreCase);
                        
                        // Check if ALL verifiable fields are verified
                        // If any field is missing from verified list, user has unverified fields
                        hasUnverifiedFields = !allVerifiableFields.All(field => verifiedFieldsLookup.Contains(field));
                        
                        // Detailed logging to debug verification status
                        _logger.LogInformation("User {UserId} has {Count} verification records: {Records}", 
                            userId, 
                            userVerifications.Count,
                            string.Join(", ", userVerifications.Select(v => $"{v.FieldName}={v.IsVerified}")));
                        
                        _logger.LogInformation("User {UserId} verified fields: {VerifiedCount}/{TotalCount} - Missing: {MissingFields}",
                            userId,
                            verifiedFieldsLookup.Count,
                            allVerifiableFields.Count,
                            string.Join(", ", allVerifiableFields.Except(verifiedFieldsLookup)));
                    }
                    else
                    {
                        // No verification records means everything is unverified
                        hasUnverifiedFields = true;
                        _logger.LogInformation("User {UserId} has NO verification records - treating as unverified", userId);
                    }

                    _logger.LogInformation("User {UserId}: OnlyIfMissingData={OnlyIfMissingData}, HasMissingData={HasMissingData}, HasUnverifiedFields={HasUnverifiedFields}", 
                        userId, request.OnlyIfMissingData, hasMissingData, hasUnverifiedFields);

                    // Only skip if explicitly told to check for missing/unverified data AND user has neither
                    if (request.OnlyIfMissingData && !hasMissingData && !hasUnverifiedFields)
                    {
                        result.SkippedNoMissingData++;
                        _logger.LogInformation("Skipping user {UserId} - no missing or unverified data", userId);
                        continue;
                    }
                    // If OnlyIfMissingData is false, send to everyone (don't skip)

                    // Official email required as per your requirement
                    var toEmail = u.Email;
                    if (string.IsNullOrWhiteSpace(toEmail))
                    {
                        result.SkippedNoOfficialEmail++;
                        continue;
                    }

                    // Build the message body
                    var fullName = string.Join(" ",
                        new[] { u.FirstName, u.MiddleName, u.LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));

                    // EXACT message you requested
                    var body = $"Dear {fullName},\n     Please Update Your Missing Informations In The HRMS.\n\nRegards,\nAdmin";

                    // Create placeholder school object for email (since CheckSchoolExists only returns boolean)
                    var school = new SchoolDto 
                    { 
                        SchoolId = request.SchoolId,
                        Email = "noreply@hrms.com", // Placeholder - configure this in appsettings if needed
                        SchoolName = "HRMS Admin"
                    };

                    var emailSend = await Task.Run(() =>
                        _sendMissingInfoNotification.SendMissingInfoNotificationAsync(u, school, "Please Update Your Profile Information", body));

                    if (emailSend.success)
                        result.Notified++;
                    else
                    _logger.LogWarning("Failed to send notification email to user {UserId}: {Message}", userId, emailSend.message);
                        result.FailedUsers.Add(u.Id!.Value.ToString());
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "NotifyMissingProfileData failed for user {UserId}", u.Id);
                    result.FailedUsers.Add(u.Id!.Value.ToString());
                }
            }

            var message = $"Attempted: {result.Attempted}, Notified: {result.Notified}, " +
                          $"SkippedNoMissingData: {result.SkippedNoMissingData}, SkippedNoOfficialEmail: {result.SkippedNoOfficialEmail}, " +
                          $"Failed: {result.FailedUsers.Count}";

            return new Result<NotifyMissingInfoResult>
            {
                Success = true,
                Message = message,
                Data = result,
                StatusCode = "200"
            };
        }

        public async Task<Result<string>> VerifyUserDetailsAsync(int schoolId, List<VerifyFieldDto> verifications, Guid adminId, CancellationToken cancellationToken)
        {
            _logger.LogInformation("Starting user verification process - AdminId: {AdminId}, VerificationCount: {Count}",
                adminId, verifications?.Count ?? 0);

            var validationResult = ValidateVerificationInput(verifications);
            if (!validationResult.Success)
                return validationResult;

            try
            {
                // Use cache to avoid slow external API calls (10 second cache)
                var cacheKey = $"Users_School_{schoolId}";
                var usersDetails = await _cache.GetOrCreateAsync(cacheKey, async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10);
                    entry.Priority = CacheItemPriority.High;
                    return await GetUsersInformations(schoolId, _client);
                });

                if (usersDetails == null || !usersDetails.Success || usersDetails.Data == null)
                    return new Result<string>
                    {
                        Success = false,
                        Message = "Failed to retrieve users for verification",
                        Errors = usersDetails?.Errors,
                        StatusCode = usersDetails?.StatusCode ?? "500"
                    };

                var userValidationResult = await ValidateVerificationUsersAsync(usersDetails.Data, verifications!);
                if (!userValidationResult.Success)
                    return userValidationResult;

                return await ProcessVerificationsBatchAsync(verifications!, adminId, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in VerifyUserDetailsAsync for admin {AdminId}", adminId);
                return new Result<string>
                {
                    Success = false,
                    Message = "An unexpected error occurred while processing verifications",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message } },
                    StatusCode = "500"
                };
            }
        }

        #region  Common Private Helpers
        private static async Task<Result<List<UserResponse>>> GetUsersInformations(int schoolId, IGenericUserClientRepository _client)
        {
            var users = await _client.GetAsync<Result<List<UserResponse>>>($"{ApiConstants.GetAllUsers}/{schoolId}");

            if (!users.Success || users.Data == null)
            {
                return new Result<List<UserResponse>>
                {
                    Success = false,
                    Message = "Failed to retrieve users from User Service",
                    Errors = users.Errors,
                    StatusCode = "502"
                };
            }

            return new Result<List<UserResponse>>
            {
                Success = true,
                Data = users.Data,
                Message = "Users retrieved successfully"
            };
        }
        #endregion

        #region  Verify User Details - Private Helpers

        private static Result<string> ValidateVerificationInput(List<VerifyFieldDto>? verifications)
        {
            if (verifications == null || verifications.Count == 0)
                return new Result<string> { Success = false, Message = "No verification data provided", StatusCode = "400" };

            if (verifications.Any(v => v.FieldName == null || v.FieldName.Count == 0 || v.FieldName.Any(string.IsNullOrWhiteSpace)))
                return new Result<string> { Success = false, Message = "Field names cannot be empty or null", StatusCode = "400" };

            var allowed = _allowedFieldsSet;
            var unknownFields = verifications
                .SelectMany(v => v.FieldName)
                .Select(fn => fn?.Trim() ?? string.Empty)
                .Where(fieldName => !string.IsNullOrWhiteSpace(fieldName) && !allowed.Contains(fieldName))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (unknownFields.Count > 0)
                return new Result<string> { Success = false, Message = $"Invalid fields: {string.Join(", ", unknownFields)}", StatusCode = "400" };

            return new Result<string> { Success = true };
        }

        private Task<Result<string>> ValidateVerificationUsersAsync(List<UserResponse> users, List<VerifyFieldDto> verifications)
        {
            var userIds = verifications.Select(v => v.UserId).Distinct().ToList();

            var existingUserIds = users
                .Where(u => u.Id.HasValue && userIds.Contains(u.Id.Value))
                .Select(u => u.Id!.Value)
                .ToHashSet();

            var invalidUserIds = userIds.Except(existingUserIds).ToList();
            if (invalidUserIds.Count > 0)
            {
                _logger.LogWarning("Invalid user IDs provided for verification: {InvalidUserIds}", string.Join(", ", invalidUserIds));
                return Task.FromResult(new Result<string>
                {
                    Success = false,
                    Message = $"The following user IDs do not exist or are deleted: {string.Join(", ", invalidUserIds)}",
                    StatusCode = "400"
                });
            }

            return Task.FromResult(new Result<string> { Success = true });
        }

        private async Task<Result<string>> ProcessVerificationsBatchAsync(List<VerifyFieldDto> verifications, Guid adminId, CancellationToken cancellationToken)
        {
            using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var currentTime = DateTime.UtcNow;

                var userIds = verifications.Select(v => v.UserId).Distinct().ToList();
                var fieldNames = verifications
                    .SelectMany(v => v.FieldName)
                    .Distinct()
                    .ToList();

                var existingStatuses = await _context.VerificationStatuses
                    .Where(vs => userIds.Contains(vs.UserId) && fieldNames.Contains(vs.FieldName))
                    .ToListAsync(cancellationToken);

                var existingStatusLookup = existingStatuses
                    .ToDictionary(vs => $"{vs.UserId}_{vs.FieldName}", vs => vs);

                var (newStatuses, updatedCount) = ProcessVerifications(verifications, adminId, currentTime, existingStatusLookup);

                if (newStatuses.Count > 0)
                {
                    await _context.VerificationStatuses.AddRangeAsync(newStatuses, cancellationToken);
                }

                var totalProcessed = updatedCount + newStatuses.Count;
                if (totalProcessed > 0)
                {
                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);

                    _logger.LogInformation(
                        "Admin {AdminId} processed {TotalCount} verification fields: {UpdatedCount} updated, {NewCount} created",
                        adminId, totalProcessed, updatedCount, newStatuses.Count);
                }
                else
                {
                    await transaction.CommitAsync(cancellationToken);
                    _logger.LogInformation("Admin {AdminId} verification request completed with no changes required", adminId);
                }

                return new Result<string>
                {
                    Success = true,
                    Message = totalProcessed > 0
                        ? $"Successfully processed {totalProcessed} verification fields ({updatedCount} updated, {newStatuses.Count} created)"
                        : "Verification request completed - no changes were required",
                    Data = totalProcessed.ToString(),
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing verification batch for admin {AdminId}", adminId);
                await transaction.RollbackAsync(cancellationToken);
                return new Result<string>
                {
                    Success = false,
                    Message = "Failed to process verification batch",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message } },
                    StatusCode = "500"
                };
            }
        }

        private static (List<VerificationStatus> newStatuses, int updatedCount) ProcessVerifications(
            List<VerifyFieldDto> verifications,
            Guid adminId,
            DateTime currentTime,
            Dictionary<string, VerificationStatus> existingStatusLookup)
        {
            var newStatuses = new List<VerificationStatus>();
            var updatedCount = 0;

            foreach (var verification in verifications)
            {
                foreach (var fieldName in verification.FieldName)
                {
                    var lookupKey = $"{verification.UserId}_{fieldName}";

                    if (existingStatusLookup.TryGetValue(lookupKey, out var existingStatus))
                    {
                        if (existingStatus.IsVerified != verification.IsVerified ||
                            existingStatus.VerifiedByAdminId != adminId)
                        {
                            existingStatus.IsVerified = verification.IsVerified;
                            existingStatus.VerifiedByAdminId = adminId;
                            existingStatus.VerifiedDate = currentTime;
                            updatedCount++;
                        }
                    }
                    else
                    {
                        newStatuses.Add(new VerificationStatus
                        {
                            UserId = verification.UserId,
                            FieldName = fieldName,
                            IsVerified = verification.IsVerified,
                            VerifiedByAdminId = adminId,
                            VerifiedDate = currentTime
                        });
                    }
                }
            }

            return (newStatuses, updatedCount);
        }

        private static readonly HashSet<string> _allowedFieldsSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Email",
            "PhoneNumber",
            "DateOfBirth",
            "PanNumber",
            "PermanentAddress",
            "CurrentAddress",
            "AlternatePhoneNumber",
            "BloodGroup",
            "MaritalStatus",
            "Education",
            "EmergencyContacts"
        };
        #endregion

        #region Get Verification Fields Helper
        private static readonly List<string> _cachedVerifiableFields = new List<string>
        {
            "Email",
            "PhoneNumber",
            "DateOfBirth",
            "PanNumber",
            "PermanentAddress",
            "CurrentAddress",
            "AlternatePhoneNumber",
            "BloodGroup",
            "MaritalStatus",
            "Education",
            "EmergencyContacts"
        };
        private static List<string> GetVerifiableFieldsOptimized()
        {
            return _cachedVerifiableFields;
        }

        #endregion
    }
}