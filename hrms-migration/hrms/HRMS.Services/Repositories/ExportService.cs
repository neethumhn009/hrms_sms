using HRMS.Entity.DTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HRMS.Services.Repositories
{
    public class ExportService : IExportService
    {
        private readonly ApplicationDbContext _context;
        private readonly IGenericUserClientRepository _userClient;

        public ExportService(ApplicationDbContext context, IGenericUserClientRepository userClient)
        {
            _context = context;
            _userClient = userClient;
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        }

        public async Task<byte[]> ExportEmployeeDataAsync(ExportEmployeeRequestDto request, int schoolId)
        {
            // Fetch user data from API
            var users = await FetchUsersAsync(schoolId, request.EmployeeIds);
            
            if (users == null || !users.Any())
            {
                throw new InvalidOperationException($"No users found for schoolId: {schoolId}");
            }
            
            var userIds = users.Where(u => u.Id.HasValue).Select(u => u.Id!.Value).ToList();
            
            if (!userIds.Any())
            {
                throw new InvalidOperationException($"All {users.Count} users have null Id. Cannot proceed with export.");
            }

            // Sequential fetch optional data
            var optionalData = await FetchOptionalDataAsync(request, userIds);

            // Generate Excel
            return GenerateExcelFile(request, users, optionalData);
        }

        private async Task<List<UserResponse>> FetchUsersAsync(int schoolId, List<Guid>? employeeIds)
        {
            var userResponse = await _userClient.GetAsync<Result<List<UserResponse>>>($"{ApiConstants.GetAllUsers}/{schoolId}");

            if (userResponse?.Success != true || userResponse.Data == null)
            {
                throw new InvalidOperationException("Failed to fetch user data from API");
            }

            // Filter by employee IDs if provided and not empty
            return employeeIds != null && employeeIds.Any()
                ? userResponse.Data.Where(u => u.Id.HasValue && employeeIds.Contains(u.Id.Value)).ToList()
                : userResponse.Data;
        }

        private async Task<OptionalDataCollection> FetchOptionalDataAsync(ExportEmployeeRequestDto request, List<Guid> userIds)
        {
            var data = new OptionalDataCollection();

            // Execute queries sequentially to avoid DbContext threading issues
            if (request.IncludeFamilyMembers)
                await FetchFamilyMembersAsync(userIds, data);

            if (request.IncludeEducationalInfo)
                await FetchEducationalInfoAsync(userIds, data);

            if (request.IncludeIdProof)
                await FetchIdProofsAsync(userIds, data);

            if (request.IncludeWorkHistory)
                await FetchWorkHistoryAsync(userIds, data);

            if (request.IncludeLastWorkingDay)
                await FetchResignationDataAsync(userIds, data);

            if (request.IncludeLeaveRules)
                await FetchLeaveRulesAsync(userIds, data);

            if (request.IncludeAttendanceRules)
                await FetchAttendanceRulesAsync(userIds, data);

            return data;
        }

        private async Task FetchFamilyMembersAsync(List<Guid> userIds, OptionalDataCollection data)
        {
            var familyMembers = await _context.FamilyMembers
                .Where(f => userIds.Contains(f.UserId))
                .AsNoTracking()
                .ToListAsync();

            data.FamilyData = familyMembers.GroupBy(f => f.UserId).ToDictionary(g => g.Key, g => g.ToList());
        }

        private async Task FetchEducationalInfoAsync(List<Guid> userIds, OptionalDataCollection data)
        {
            var education = await _context.EducationalQualifications
                .Where(e => userIds.Contains(e.UserId))
                .AsNoTracking()
                .ToListAsync();

            data.EducationData = education.GroupBy(e => e.UserId).ToDictionary(g => g.Key, g => g.ToList());
        }

        private async Task FetchIdProofsAsync(List<Guid> userIds, OptionalDataCollection data)
        {
            var idProofs = await _context.IdProofs
                .Where(i => userIds.Contains(i.UserId))
                .AsNoTracking()
                .ToListAsync();

            data.IdProofData = idProofs.GroupBy(i => i.UserId).ToDictionary(g => g.Key, g => g.ToList());
        }

        private async Task FetchWorkHistoryAsync(List<Guid> userIds, OptionalDataCollection data)
        {
            var workDetails = await _context.WorkDetails
                .Where(w => userIds.Contains(w.UserId))
                .AsNoTracking()
                .ToListAsync();

            data.WorkHistoryData = workDetails.GroupBy(w => w.UserId).ToDictionary(g => g.Key, g => g.ToList());
        }

        private async Task FetchResignationDataAsync(List<Guid> userIds, OptionalDataCollection data)
        {
            var resignations = await _context.ResignationForms
                .Where(r => r.UserId.HasValue && userIds.Contains(r.UserId.Value))
                .AsNoTracking()
                .ToListAsync();

            data.ResignationData = resignations
                .GroupBy(r => r.UserId!.Value)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.ResignationDate).FirstOrDefault());
        }

        private async Task FetchLeaveRulesAsync(List<Guid> userIds, OptionalDataCollection data)
        {
            var assignRules = await _context.AssignRules
                .Where(ar => ar.UserId.HasValue && userIds.Contains(ar.UserId.Value))
                .Join(_context.CompanyRules,
                    ar => ar.RuleId,
                    cr => cr.Id,
                    (ar, cr) => new { ar.UserId, LeaveRuleName = cr.LeaveName })
                .AsNoTracking()
                .ToListAsync();

            data.LeaveRulesData = assignRules
                .Where(ar => ar.UserId.HasValue)
                .GroupBy(ar => ar.UserId!.Value)
                .ToDictionary(g => g.Key, g => g.Select(x => x.LeaveRuleName ?? "").Where(x => !string.IsNullOrEmpty(x)).ToList());
        }

        private async Task FetchAttendanceRulesAsync(List<Guid> userIds, OptionalDataCollection data)
        {
            var assignAttendanceRules = await _context.AssignAttendanceRules
                .Where(aar => aar.UserId.HasValue && userIds.Contains(aar.UserId.Value))
                .Join(_context.AttendanceRules,
                    aar => aar.AttendanceRuleId,
                    ar => ar.Id,
                    (aar, ar) => new { aar.UserId, RuleName = ar.RuleName })
                .AsNoTracking()
                .ToListAsync();

            data.AttendanceRulesData = assignAttendanceRules
                .Where(aar => aar.UserId.HasValue)
                .GroupBy(aar => aar.UserId!.Value)
                .ToDictionary(g => g.Key, g => g.Select(x => x.RuleName).ToList());
        }

        private byte[] GenerateExcelFile(ExportEmployeeRequestDto request, List<UserResponse> users, OptionalDataCollection data)
        {
            using var package = new ExcelPackage();
            var worksheet = package.Workbook.Worksheets.Add("Employee Data");

            // Write headers
            var headers = BuildHeaders(request);
            WriteHeaders(worksheet, headers);

            // Write data rows
            WriteDataRows(worksheet, request, users, data);

            // Auto-fit columns
            worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

            return package.GetAsByteArray();
        }

        private static List<string> BuildHeaders(ExportEmployeeRequestDto request)
        {
            var headers = new List<string>
            {
                "Employee ID", "Employee Name", "Department", "Designation",
                "Primary Manager", "Job Title", "DOJ", "Work Location", "Employee Status"
            };

            if (request.IncludeMaritalStatus) headers.Add("Marital Status");
            if (request.IncludeCurrentAddress) headers.Add("Current Address");
            if (request.IncludePermanentAddress) headers.Add("Permanent Address");
            if (request.IncludeBloodGroup) headers.Add("Blood Group");
            if (request.IncludeEducationalInfo) headers.Add("Educational Info");
            if (request.IncludeFamilyMembers) headers.Add("Family Members");
            if (request.IncludeIdProof) headers.Add("ID Proof");
            if (request.IncludeWorkHistory) headers.Add("Work History");
            if (request.IncludeLeaveRules) headers.Add("Leave Rules");
            if (request.IncludeAttendanceRules) headers.Add("Attendance Rules");
            if (request.IncludeLastWorkingDay) headers.Add("Last Working Day");

            return headers;
        }

        private static void WriteHeaders(ExcelWorksheet worksheet, List<string> headers)
        {
            for (int i = 0; i < headers.Count; i++)
            {
                worksheet.Cells[1, i + 1].Value = headers[i];
                worksheet.Cells[1, i + 1].Style.Font.Bold = true;
            }
        }

        private static void WriteDataRows(ExcelWorksheet worksheet, ExportEmployeeRequestDto request, 
            List<UserResponse> users, OptionalDataCollection data)
        {
            int row = 2;
            foreach (var user in users)
            {
                if (!user.Id.HasValue) continue;

                int col = WriteRequiredFields(worksheet, row, user);
                WriteOptionalFields(worksheet, row, col, request, user, data);
                row++;
            }
        }

        private static int WriteRequiredFields(ExcelWorksheet worksheet, int row, UserResponse user)
        {
            int col = 1;
            worksheet.Cells[row, col++].Value = user.employeeId;
            worksheet.Cells[row, col++].Value = $"{user.FirstName} {user.MiddleName} {user.LastName}".Trim();
            worksheet.Cells[row, col++].Value = user.DepartmentName;
            worksheet.Cells[row, col++].Value = user.DesignationName;
            worksheet.Cells[row, col++].Value = user.ManagerName;
            worksheet.Cells[row, col++].Value = user.Profession;
            worksheet.Cells[row, col++].Value = user.DateOfJoin?.ToString("yyyy-MM-dd");
            worksheet.Cells[row, col++].Value = user.workLocationId?.ToString();
            worksheet.Cells[row, col++].Value = GetUserStatus(user.Status);
            return col;
        }

        private static void WriteOptionalFields(ExcelWorksheet worksheet, int row, int startCol, 
            ExportEmployeeRequestDto request, UserResponse user, OptionalDataCollection data)
        {
            var userId = user.Id!.Value;
            int col = startCol;

            if (request.IncludeMaritalStatus)
                worksheet.Cells[row, col++].Value = user.MaritalStatus;

            if (request.IncludeCurrentAddress)
                worksheet.Cells[row, col++].Value = user.Address;

            if (request.IncludePermanentAddress)
                worksheet.Cells[row, col++].Value = user.Address;

            if (request.IncludeBloodGroup)
                worksheet.Cells[row, col++].Value = "";

            if (request.IncludeEducationalInfo)
                worksheet.Cells[row, col++].Value = FormatEducationalInfo(data.EducationData?.GetValueOrDefault(userId));

            if (request.IncludeFamilyMembers)
                worksheet.Cells[row, col++].Value = FormatFamilyMembers(data.FamilyData?.GetValueOrDefault(userId));

            if (request.IncludeIdProof)
                worksheet.Cells[row, col++].Value = FormatIdProofs(data.IdProofData?.GetValueOrDefault(userId));

            if (request.IncludeWorkHistory)
                worksheet.Cells[row, col++].Value = FormatWorkHistory(data.WorkHistoryData?.GetValueOrDefault(userId));

            if (request.IncludeLeaveRules)
                worksheet.Cells[row, col++].Value = FormatRules(data.LeaveRulesData?.GetValueOrDefault(userId));

            if (request.IncludeAttendanceRules)
                worksheet.Cells[row, col++].Value = FormatRules(data.AttendanceRulesData?.GetValueOrDefault(userId));

            if (request.IncludeLastWorkingDay)
                worksheet.Cells[row, col++].Value = data.ResignationData?.GetValueOrDefault(userId)?.ActualLastWorkingDay?.ToString("yyyy-MM-dd");
        }

        private static string FormatEducationalInfo(List<EducationalQualification>? education)
        {
            return education != null
                ? string.Join("; ", education.Select(e => $"{e.Qualification} - {e.Institution}"))
                : "";
        }

        private static string FormatFamilyMembers(List<FamilyMember>? family)
        {
            return family != null
                ? string.Join("; ", family.Select(f => $"{f.Name} ({f.Relationship})"))
                : "";
        }

        private static string FormatIdProofs(List<IdProof>? idProofs)
        {
            return idProofs != null
                ? string.Join("; ", idProofs.Select(i => $"{i.DocumentType}: {i.DocumentNumber}"))
                : "";
        }

        private static string FormatWorkHistory(List<WorkDetail>? workHistory)
        {
            return workHistory != null
                ? string.Join("; ", workHistory.Select(w => w.CompanyName))
                : "";
        }

        private static string FormatRules(List<string>? rules)
        {
            return rules != null ? string.Join("; ", rules) : "";
        }

        private static string GetUserStatus(Entity.Common.Enum.UserStatus? status)
        {
            if (status == null) return "Unknown";
            return status switch
            {
                Entity.Common.Enum.UserStatus.Active => "Active",
                Entity.Common.Enum.UserStatus.Inactive => "Inactive",
                Entity.Common.Enum.UserStatus.Onboarding => "Onboarding",
                _ => "Unknown"
            };
        }
    }

    // Helper class to hold optional data collections
    internal class OptionalDataCollection
    {
        public Dictionary<Guid, List<FamilyMember>>? FamilyData { get; set; }
        public Dictionary<Guid, List<EducationalQualification>>? EducationData { get; set; }
        public Dictionary<Guid, List<IdProof>>? IdProofData { get; set; }
        public Dictionary<Guid, List<WorkDetail>>? WorkHistoryData { get; set; }
        public Dictionary<Guid, ResignationForm?>? ResignationData { get; set; }
        public Dictionary<Guid, List<string>>? LeaveRulesData { get; set; }
        public Dictionary<Guid, List<string>>? AttendanceRulesData { get; set; }
    }
}
