using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using iText.IO.Font.Constants;
using iText.IO.Image;
using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas;
using iText.Layout;
using iText.Layout.Borders;
using iText.Layout.Element;
using iText.Layout.Properties;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace HRMS.Services.Repositories
{
    public class ExperienceCertificateService : IExperienceCertificateService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ExperienceCertificateService> _logger;
        private readonly IGenericUserClientRepository _userClient;
        private readonly IWebHostEnvironment _environment;
        private readonly IHttpClientFactory _httpFactory;
        private readonly IConfiguration _config;

        private readonly HttpClient _smsHttp;
        private readonly Uri _smsBaseUri;

        public ExperienceCertificateService(
            ApplicationDbContext context,
            ILogger<ExperienceCertificateService> logger,
            IGenericUserClientRepository userClient,
            IWebHostEnvironment environment,
            IHttpClientFactory httpFactory,
            IConfiguration config)
        {
            _context = context;
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _userClient = userClient;
            _environment = environment;
            _httpFactory = httpFactory;
            _config = config;

            var baseUrl = NormalizeBaseUrl(_config["ApiConfiguration:ClientUrl"]);
            _smsBaseUri = new Uri(baseUrl, UriKind.Absolute);

            _smsHttp = _httpFactory?.CreateClient("sms") ?? new HttpClient();
            if (_smsHttp.BaseAddress == null) _smsHttp.BaseAddress = _smsBaseUri;

            _logger.LogInformation("ExperienceCertificateService: SMS Base URL set to {Base}", _smsBaseUri);
        }

        // -----------------------
        // Public API
        // -----------------------
        public async Task<Result<ExperienceCertificateDto>> GenerateAsync(int resignationId)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting experience certificate generation. OperationId: {OperationId}, ResignationId: {ResignationId}",
                operationId, resignationId);

            try
            {
                // 1) Resignation row
                var resignation = await _context.ResignationForms
                    .FirstOrDefaultAsync(r => r.Id == resignationId);

                if (resignation == null)
                {
                    return new Result<ExperienceCertificateDto>
                    {
                        Success = false,
                        Message = "Resignation not found",
                        StatusCode = "404"
                    };
                }

                // 2) Already exists?
                var existingCert = await _context.ExperienceCertificates
                    .FirstOrDefaultAsync(c => c.ResignationId == resignationId);

                if (existingCert != null)
                {
                    return new Result<ExperienceCertificateDto>
                    {
                        Success = true,
                        Data = MapToDto(existingCert),
                        Message = "Experience certificate already exists"
                    };
                }

                // 3) User details
                var userResult = await _userClient.GetAsync<Result<UserResponse>>(
                    $"{ApiConstants.GetUserDetails}/{resignation.UserId}");
                if (!userResult.Success || userResult.Data == null)
                {
                    return new Result<ExperienceCertificateDto>
                    {
                        Success = false,
                        Message = "User not found",
                        StatusCode = "404"
                    };
                }
                var user = userResult.Data;

                // 4) Company profile (fallback branding)
                var companyProfile = await _context.CompanyProfiles.FirstOrDefaultAsync();

                // 5) School details (mirror of PayRegisterService logic)
                var schoolHeader = await ResolveSchoolHeaderAsync(resignation, user, CancellationToken.None);

                // 6) Generate PDF (brand with school if available; fallback to company)
                var certificateData = await GeneratePdfCertificateAsync(
                    resignation,
                    user,
                    companyProfile,
                    schoolHeader // may be null, handled in method
                );

                // 7) Save file
                var fileName = $"experience_certificate_{resignation.UserId}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf";
                var certificatesDir = Path.Combine(_environment.ContentRootPath, "wwwroot", "certificates");
                if (!Directory.Exists(certificatesDir)) Directory.CreateDirectory(certificatesDir);

                var filePath = Path.Combine(certificatesDir, fileName);
                await File.WriteAllBytesAsync(filePath, certificateData);

                // 8) Persist record
                var certificate = new ExperienceCertificate
                {
                    UserId = resignation.UserId!.Value,
                    ResignationId = resignationId,
                    CertificateFilePath = $"/certificates/{fileName}",
                    IssuedDate = DateTime.UtcNow
                };
                _context.ExperienceCertificates.Add(certificate);
                await _context.SaveChangesAsync();

                return new Result<ExperienceCertificateDto>
                {
                    Success = true,
                    Data = MapToDto(certificate),
                    Message = "Experience certificate generated successfully",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating experience certificate. ResignationId: {ResignationId}", resignationId);
                return new Result<ExperienceCertificateDto>
                {
                    Success = false,
                    Message = "Failed to generate experience certificate",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<byte[]>> DownloadAsync(int certificateId, Guid userId)
        {
            try
            {
                var certificate = await _context.ExperienceCertificates
                    .FirstOrDefaultAsync(c => c.Id == certificateId && c.UserId == userId);

                if (certificate == null)
                {
                    return new Result<byte[]>
                    {
                        Success = false,
                        Message = "Certificate not found or access denied",
                        StatusCode = "404"
                    };
                }

                var filePath = Path.Combine(_environment.ContentRootPath, "wwwroot", certificate.CertificateFilePath.TrimStart('/'));
                if (!File.Exists(filePath))
                {
                    return new Result<byte[]>
                    {
                        Success = false,
                        Message = "Certificate file not found",
                        StatusCode = "404"
                    };
                }

                var fileBytes = await File.ReadAllBytesAsync(filePath);

                _context.CertificateDownloadLogs.Add(new CertificateDownloadLog
                {
                    CertificateId = certificateId,
                    UserId = userId,
                    DownloadDate = DateTime.UtcNow,
                    IpAddress = "N/A"
                });
                await _context.SaveChangesAsync();

                return new Result<byte[]>
                {
                    Success = true,
                    Data = fileBytes,
                    Message = "Certificate downloaded successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error downloading certificate. CertificateId: {CertificateId}, UserId: {UserId}",
                    certificateId, userId);
                return new Result<byte[]>
                {
                    Success = false,
                    Message = "Failed to download certificate",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<IEnumerable<ExperienceCertificateDto>>> GetByUserAsync(Guid userId)
        {
            try
            {
                var certificates = await _context.ExperienceCertificates
                    .Where(c => c.UserId == userId)
                    .OrderByDescending(c => c.IssuedDate)
                    .ToListAsync();

                string? phoneNumber = null;
                string? staffId = null;
                try
                {
                    var userResult = await _userClient.GetAsync<Result<UserResponse>>(
                        $"{ApiConstants.GetUserDetails}/{userId}");
                    if (userResult.Success && userResult.Data != null)
                    {
                        phoneNumber = userResult.Data.PhoneNumber;
                        staffId = userResult.Data.employeeId;
                    }
                }
                catch (Exception exFetch)
                {
                    _logger.LogWarning(exFetch, "Failed to fetch user details. UserId: {UserId}", userId);
                }

                var dtos = certificates.Select(c =>
                {
                    var dto = MapToDto(c);
                    dto.PhoneNumber = phoneNumber;
                    dto.StaffId = staffId;
                    return dto;
                });

                return new Result<IEnumerable<ExperienceCertificateDto>>
                {
                    Success = true,
                    Data = dtos,
                    Message = "Certificates retrieved successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving certificates for user. UserId: {UserId}", userId);
                return new Result<IEnumerable<ExperienceCertificateDto>>
                {
                    Success = false,
                    Message = "Failed to retrieve certificates",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<ExperienceCertificateDto?>> GetByIdAsync(int id)
        {
            try
            {
                var certificate = await _context.ExperienceCertificates
                    .FirstOrDefaultAsync(c => c.Id == id);

                if (certificate == null)
                {
                    return new Result<ExperienceCertificateDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Certificate not found",
                        StatusCode = "404"
                    };
                }

                return new Result<ExperienceCertificateDto?>
                {
                    Success = true,
                    Data = MapToDto(certificate),
                    Message = "Certificate retrieved successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving certificate. CertificateId: {CertificateId}", id);
                return new Result<ExperienceCertificateDto?>
                {
                    Success = false,
                    Message = "Failed to retrieve certificate",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<bool>> DeleteAsync(int id)
        {
            try
            {
                var certificate = await _context.ExperienceCertificates
                    .FirstOrDefaultAsync(c => c.Id == id);

                if (certificate == null)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Certificate not found",
                        StatusCode = "404"
                    };
                }

                var filePath = Path.Combine(_environment.ContentRootPath, "wwwroot", certificate.CertificateFilePath.TrimStart('/'));
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }

                _context.ExperienceCertificates.Remove(certificate);
                await _context.SaveChangesAsync();

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Certificate deleted successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting certificate. CertificateId: {CertificateId}", id);
                return new Result<bool>
                {
                    Success = false,
                    Message = "Failed to delete certificate",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<int>> AutoGenerateForEligibleResignationsAsync()
        {
            var operationId = Guid.NewGuid();
            try
            {
                var currentDate = DateTime.Now.Date;

                var eligibleResignations = await _context.ResignationForms
                    .Where(r => r.Status == ResignationStatus.Approved
                                && r.ActualLastWorkingDay.HasValue
                                && r.ActualLastWorkingDay.Value.Date <= currentDate
                                && !_context.ExperienceCertificates.Any(c => c.ResignationId == r.Id))
                    .ToListAsync();

                int generatedCount = 0;
                foreach (var resignation in eligibleResignations)
                {
                    try
                    {
                        var result = await GenerateAsync(resignation.Id);
                        if (result.Success) generatedCount++;
                    }
                    catch (Exception exEach)
                    {
                        _logger.LogWarning(exEach, "Auto-generate failed for ResignationId={Id}", resignation.Id);
                    }
                }

                return new Result<int>
                {
                    Success = true,
                    Data = generatedCount,
                    Message = $"Auto-generated {generatedCount} experience certificates"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during automatic certificate generation. OperationId: {OperationId}", operationId);
                return new Result<int>
                {
                    Success = false,
                    Message = "Failed to auto-generate certificates",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // -----------------------
        // PDF (professional layout with school branding)
        // -----------------------
        private async Task<byte[]> GeneratePdfCertificateAsync(
     ResignationForm resignation,
     UserResponse user,
     CompanyProfile? companyProfile,
     SchoolHeader? schoolHeader)
        {
            using var stream = new MemoryStream();
            using var writer = new PdfWriter(stream);
            using var pdf = new PdfDocument(writer);
            using var doc = new Document(pdf);

            // Page margins (similar look)
            doc.SetMargins(36, 36, 36, 36);

            // Fonts
            var headerFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);
            var bodyFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

            // Branding
            var brandName = schoolHeader?.SchoolName
                            ?? companyProfile?.RegisteredCompanyName
                            ?? companyProfile?.BrandName
                            ?? "Company Name";

            var brandLogo = schoolHeader?.SchoolLogoUrl;

            // ---------- TOP LOGO (CENTER) ----------
            if (!string.IsNullOrWhiteSpace(brandLogo))
            {
                try
                {
                    var imgData = ImageDataFactory.Create(brandLogo);
                    var img = new Image(imgData)
                        .ScaleToFit(120, 60)
                        .SetAutoScale(false)
                        .SetHorizontalAlignment(HorizontalAlignment.CENTER)
                        .SetMarginTop(30)
                        .SetMarginBottom(30);

                    doc.Add(img);
                }
                catch (Exception exLogo)
                {
                    // If logo fails, just continue without it
                    _logger.LogWarning(exLogo, "Experience PDF: logo load failed from {Url}", brandLogo);
                }
            }
            else
            {
                // Add some top spacing even if logo is missing
                doc.Add(new Paragraph("\n").SetMarginTop(40));
            }

            // ---------- TITLE: EXPERIENCE CERTIFICATE ----------
            doc.Add(
                new Paragraph("EXPERIENCE CERTIFICATE")
                    .SetFont(headerFont)
                    .SetFontSize(16)
                    .SetBold()
                    .SetUnderline(0.7f, -2f) // thickness, offset
                    .SetTextAlignment(TextAlignment.CENTER)
                    .SetMarginBottom(35)
            );

            // ---------- EMPLOYEE NAME (CENTER, BOLD) ----------
            var fullName = $"{user.FirstName} {user.MiddleName} {user.LastName}".Trim();
            var displayName = string.IsNullOrWhiteSpace(fullName)
                ? "EMPLOYEE NAME"
                : fullName.ToUpperInvariant();

            doc.Add(
                new Paragraph(displayName)
                    .SetFont(headerFont)
                    .SetFontSize(16)
                    .SetBold()
                    .SetTextAlignment(TextAlignment.CENTER)
                    .SetMarginBottom(30)
            );

            // ---------- BODY TEXT (CENTERED PARAGRAPHS) ----------
            var joiningDate = user.DateOfJoin?.ToString("dd MMMM yyyy") ?? "N/A";
            var lastWorkingDate = resignation.ActualLastWorkingDay?.ToString("dd MMMM yyyy") ?? "N/A";
            var designation = user.DesignationName ?? "Employee";

            // First paragraph
            var p1 = new Paragraph()
                .SetFont(bodyFont)
                .SetFontSize(11)
                .SetTextAlignment(TextAlignment.CENTER)
                .SetFixedLeading(18)
                .SetMarginBottom(18);

            p1.Add("This is to certify that Mr./Ms. ");
            p1.Add(new Text(fullName).SetFont(headerFont));
            p1.Add(" was employed as an ");
            p1.Add(new Text(designation).SetFont(headerFont));
            p1.Add(" with our organization from ");
            p1.Add(new Text(joiningDate).SetFont(headerFont));
            p1.Add(" to ");
            p1.Add(new Text(lastWorkingDate).SetFont(headerFont));
            p1.Add(".");

            doc.Add(p1);

            // Second paragraph (performance)
            var p2 = new Paragraph()
                .SetFont(bodyFont)
                .SetFontSize(11)
                .SetTextAlignment(TextAlignment.CENTER)
                .SetFixedLeading(18)
                .SetMarginBottom(60);

            p2.Add($"{fullName} has demonstrated professionalism, dedication, and commitment to his/her responsibilities during the tenure with us. ");
            p2.Add("He/She has been found to be hardworking, sincere, and has maintained good relationships with colleagues and management.");

            doc.Add(p2);

            // ---------- SIGNATURE AREA ----------
            var sigTable = new Table(UnitValue.CreatePercentArray(new float[] { 50, 50 }))
                .UseAllAvailableWidth()
                .SetMarginTop(40);

            // Left: HR Management
            var leftCell = new Cell()
                .SetBorder(Border.NO_BORDER)
                .SetTextAlignment(TextAlignment.LEFT);

            leftCell.Add(
                new Paragraph("_________________________")
                    .SetFont(bodyFont)
                    .SetFontSize(10)
                    .SetMarginBottom(8)
            );
            leftCell.Add(
                new Paragraph("HR Management")
                    .SetFont(headerFont)
                    .SetFontSize(11)
                    .SetMarginBottom(2)
            );
            leftCell.Add(
                new Paragraph("Human Resources Department")
                    .SetFont(bodyFont)
                    .SetFontSize(10)
            );

            sigTable.AddCell(leftCell);

            // Right: Authorized Signature
            var rightCell = new Cell()
                .SetBorder(Border.NO_BORDER)
                .SetTextAlignment(TextAlignment.RIGHT);

            rightCell.Add(
                new Paragraph("_________________________")
                    .SetFont(bodyFont)
                    .SetFontSize(10)
                    .SetMarginBottom(8)
            );
            rightCell.Add(
                new Paragraph("Authorized Signature")
                    .SetFont(headerFont)
                    .SetFontSize(11)
                    .SetMarginBottom(2)
            );
            rightCell.Add(
                new Paragraph(brandName)
                    .SetFont(bodyFont)
                    .SetFontSize(10)
            );

            sigTable.AddCell(rightCell);

            doc.Add(sigTable);

            // ---------- PAGE BORDER (LIGHT GRAY BOX) ----------
            doc.Flush(); // ensure page exists

            var page = pdf.GetFirstPage();
            var pageSize = page.GetPageSize();
            var canvas = new PdfCanvas(page);

            float borderMargin = 20f;

            canvas
                .SetLineWidth(0.7f)
                .SetStrokeColor(ColorConstants.LIGHT_GRAY)
                .Rectangle(
                    borderMargin,
                    borderMargin,
                    pageSize.GetWidth() - 2 * borderMargin,
                    pageSize.GetHeight() - 2 * borderMargin
                )
                .Stroke();

            doc.Close();
            return stream.ToArray();
        }


        // -----------------------
        // Helpers (branding + math)
        // -----------------------

        private static string NormalizeBaseUrl(string? raw)
        {
            var s = (raw ?? string.Empty).Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(s))
                throw new InvalidOperationException("Missing ApiConfiguration:ClientUrl.");
            if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                s = "https://" + s.TrimStart('/');
            }
            if (!s.EndsWith("/")) s += "/";
            return s;
        }

        private string ToAbsolute(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            if (Uri.TryCreate(path, UriKind.Absolute, out var abs)) return abs.ToString();
            return $"{_smsBaseUri.ToString().TrimEnd('/')}/{path.TrimStart('/')}";
        }

        private async Task<SchoolHeader?> ResolveSchoolHeaderAsync(ResignationForm resignation, UserResponse user, CancellationToken ct)
        {
            try
            {
                // Try to resolve SchoolId flexibly (resignation.SchoolId preferred)
                int? schoolId = TryGetIntProperty(resignation, "SchoolId");
                if (!schoolId.HasValue) schoolId = TryGetIntProperty(user, "SchoolId");

                if (!schoolId.HasValue) return null;

                // 1) Primary: typed client result
                var schRes = await _userClient.GetAsync<Result<SchoolDetailsResponse>>(
                    $"{ApiConstants.SchoolDetails}/{schoolId.Value}");
                SchoolDetailsResponse? school = null;

                if (schRes?.Success == true && schRes.Data != null)
                {
                    school = schRes.Data;
                }
                else
                {
                    // 2) Fallback: raw JSON
                    var json = await _smsHttp.GetStringAsync($"{ApiConstants.SchoolDetails}/{schoolId.Value}", ct);
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;
                    school = new SchoolDetailsResponse
                    {
                        Id = root.GetProperty("id").GetInt32(),
                        SchoolName = root.TryGetProperty("schoolName", out var sn) ? sn.GetString() : null,
                        Address = root.TryGetProperty("address", out var ad) ? ad.GetString() : null,
                        City = root.TryGetProperty("city", out var c) ? c.GetString() : null,
                        State = root.TryGetProperty("state", out var st) ? st.GetString() : null,
                        PinCode = root.TryGetProperty("pinCode", out var pc) ? pc.GetString() : null,
                        Logo = root.TryGetProperty("logo", out var lg) ? lg.GetString() : null
                    };
                }

                if (school == null) return null;

                var addressLine = string.Join(", ",
                    new[] { school.Address, school.City, school.State, school.PinCode }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));

                return new SchoolHeader
                {
                    SchoolName = school.SchoolName ?? string.Empty,
                    SchoolAddressLine = addressLine,
                    SchoolLogoUrl = ToAbsolute(school.Logo)
                };
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to resolve School header for experience certificate.");
                return null;
            }
        }

        private static int? TryGetIntProperty(object source, string name)
        {
            try
            {
                var prop = source.GetType().GetProperty(name);
                if (prop == null) return null;
                var val = prop.GetValue(source);
                if (val == null) return null;
                if (val is int i) return i;
                if (int.TryParse(val.ToString(), out var n)) return n;
            }
            catch { /* ignore */ }
            return null;
        }

        private string CalculateExperience(DateTime? joiningDate, DateTime? lastWorkingDate)
        {
            if (!joiningDate.HasValue || !lastWorkingDate.HasValue) return "N/A";

            var experience = lastWorkingDate.Value - joiningDate.Value;
            var years = (int)(experience.TotalDays / 365.25);
            var months = (int)((experience.TotalDays % 365.25) / 30.44);

            if (years > 0 && months > 0) return $"{years} year(s) and {months} month(s)";
            if (years > 0) return $"{years} year(s)";
            if (months > 0) return $"{months} month(s)";
            return "Less than a month";
        }

        private static ExperienceCertificateDto MapToDto(ExperienceCertificate certificate)
        {
            return new ExperienceCertificateDto
            {
                Id = certificate.Id,
                UserId = certificate.UserId,
                ResignationId = certificate.ResignationId,
                CertificateFilePath = certificate.CertificateFilePath,
                IssuedDate = certificate.IssuedDate
            };
        }

        // lightweight header model for PDF branding
        private sealed class SchoolHeader
        {
            public string SchoolName { get; set; } = "";
            public string SchoolAddressLine { get; set; } = "";
            public string SchoolLogoUrl { get; set; } = "";
        }

        // match the DTO already used in PayRegisterService
        private sealed class SchoolDetailsResponse
        {
            public int Id { get; set; }
            public string? SchoolName { get; set; }
            public string? Address { get; set; }
            public string? City { get; set; }
            public string? State { get; set; }
            public string? PinCode { get; set; }
            public string? Logo { get; set; }
        }
    }
}
