using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.PayRegisterDTO;
using HRMS.Entity.DTO.PayslipDTO;
using HRMS.Entity.DTO.SalaryRevisionDTO;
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
using iText.Layout;
using iText.Layout.Borders;
using iText.Layout.Element;
using iText.Layout.Properties;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Org.BouncyCastle.Ocsp;
using System.Linq;
using static Org.BouncyCastle.Math.EC.ECCurve;
using PayrollPayoutStatus = HRMS.Entity.Common.Enum.PayoutStatus;
namespace HRMS.Services.Repositories
{
    public class PayRegisterService : IPayRegisterService
    {
        private readonly ApplicationDbContext _db;
        private readonly ISalaryRevisionService _revisionSvc;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<PayRegisterService> _logger;
        private readonly IHttpClientFactory _httpFactory;
        private readonly HttpClient _smsHttp;
        private readonly Uri _smsBaseUri;
        private readonly IConfiguration _config;
        public PayRegisterService(
            ApplicationDbContext db,
            ISalaryRevisionService revisionSvc,
            IGenericUserClientRepository userClient,
            ILogger<PayRegisterService> logger,
            IHttpClientFactory httpFactory,
            IConfiguration config)
        {
            _db = db;
            _revisionSvc = revisionSvc;
            _userClient = userClient;
            _logger = logger;
            _config = config;
            _httpFactory = httpFactory;
            var baseUrl = NormalizeBaseUrl(_config["ApiConfiguration:ClientUrl"]);
            _smsBaseUri = new Uri(baseUrl, UriKind.Absolute);
            _smsHttp = _httpFactory?.CreateClient("sms") ?? new HttpClient();
            if (_smsHttp.BaseAddress == null)
                _smsHttp.BaseAddress = _smsBaseUri;
            _logger.LogInformation("SMS Base URL set to {Base}", _smsBaseUri);
        }
        private static string NormalizeBaseUrl(string? raw)
        {
            var s = (raw ?? string.Empty).Trim().Trim('"'); // remove spaces & accidental quotes
            if (string.IsNullOrWhiteSpace(s))
                throw new InvalidOperationException("Missing ApiConfiguration:ClientUrl.");
            if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                // default to https if scheme omitted
                s = "https://" + s.TrimStart('/');
            }
            if (!s.EndsWith("/")) s += "/";
            return s;
        }
        private static string NormalizeName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return string.Empty;
            // keep only letters/digits, lowercase
            return new string(name.Where(char.IsLetterOrDigit)
                                  .Select(char.ToLowerInvariant)
                                  .ToArray());
        }
        private static string NumberToWordsINR(decimal amount)
        {
            if (amount < 0) return "MINUS " + NumberToWordsINR(Math.Abs(amount));
            long rupees = (long)Math.Floor(amount);
            int paise = (int)Math.Round((amount - rupees) * 100M);
            string words = ToIndianWords(rupees) + " RUPEES";
            if (paise > 0) words += " AND " + ToIndianWords(paise) + " PAISE";
            return words;
        }
        private static string ToIndianWords(long num)
        {
            if (num == 0) return "ZERO";
            string[] ones = {"","ONE","TWO","THREE","FOUR","FIVE","SIX","SEVEN","EIGHT","NINE","TEN","ELEVEN","TWELVE",
        "THIRTEEN","FOURTEEN","FIFTEEN","SIXTEEN","SEVENTEEN","EIGHTEEN","NINETEEN"};
            string[] tens = { "", "", "TWENTY", "THIRTY", "FORTY", "FIFTY", "SIXTY", "SEVENTY", "EIGHTY", "NINETY" };
            if (num < 20) return ones[num];
            if (num < 100) return tens[num / 10] + (num % 10 > 0 ? " " + ones[num % 10] : "");
            if (num < 1000) return ones[num / 100] + " HUNDRED" + (num % 100 > 0 ? " " + ToIndianWords(num % 100) : "");
            if (num < 100000) return ToIndianWords(num / 1000) + " THOUSAND" + (num % 1000 > 0 ? " " + ToIndianWords(num % 1000) : "");
            if (num < 10000000) return ToIndianWords(num / 100000) + " LAKH" + (num % 100000 > 0 ? " " + ToIndianWords(num % 100000) : "");
            return ToIndianWords(num / 10000000) + " CRORE" + (num % 10000000 > 0 ? " " + ToIndianWords(num % 10000000) : "");
        }
        private static string ComputeFinancialYear(int year, int month)
        {
            var start = (month >= 4) ? year : (year - 1);
            var end = start + 1;
            return $"{start}-{end}";
        }
        private async Task<PayslipViewDto?> BuildPayslipModelAsync(Guid userId, int schoolId, int year, int month, CancellationToken ct)
        {
            // 1) exact pay register + items
            var reg = await _db.PayRegisters
                .Include(r => r.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.UserId == userId && r.SchoolId == schoolId && r.Year == year && r.Month == month, ct);
            if (reg is null)
            {
                _logger.LogWarning("Payslip model not found: user={UserId}, school={SchoolId}, ym={Year}-{Month}",
                    userId, schoolId, year, month);
                return null;
            }
            // 2) SCHOOL DETAILS from SMS
            // 2) SCHOOL DETAILS from SMS
            SchoolDetailsResponse? school = null;
            try
            {
                // First, try your typed Result<T> client
                var schRes = await _userClient.GetAsync<Result<SchoolDetailsResponse>>(
                    $"{ApiConstants.SchoolDetails}/{schoolId}");
                if (schRes?.Success == true && schRes.Data != null)
                {
                    school = schRes.Data;
                }
                else
                {
                    // Fallback: raw JSON with the base URL from appsettings
                    var json = await _smsHttp.GetStringAsync($"{ApiConstants.SchoolDetails}/{schoolId}", ct);
                    using var doc = System.Text.Json.JsonDocument.Parse(json);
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
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch SchoolDetails for schoolId={SchoolId}", schoolId);
            }
            // Make the (possibly relative) logo absolute (e.g., "Uploads/logo/..")
            string? ToAbsolute(string? path)
            {
                if (string.IsNullOrWhiteSpace(path)) return null;
                if (Uri.TryCreate(path, UriKind.Absolute, out var abs)) return abs.ToString();
                return $"{_smsBaseUri.ToString().TrimEnd('/')}/{path.TrimStart('/')}";
            }
            var absoluteLogo = ToAbsolute(school?.Logo);
            var schoolAddressLine = string.Join(", ",
                new[] { school?.Address, school?.City, school?.State, school?.PinCode }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            // 3) SalaryComponents flags for add/deduct
            var compIds = (reg.Items ?? new List<PayRegisterItem>()).Select(i => i.ComponentId).Distinct().ToList();
            var compFlags = await _db.SalaryComponents
                .AsNoTracking()
                .Where(c => c.SchoolId == reg.SchoolId && compIds.Contains(c.Id))
                .Select(c => new { c.Id, c.IsAdd, c.IsDeduct })
                .ToDictionaryAsync(x => x.Id, x => (x.IsAdd, x.IsDeduct), ct);
            // 4) materialize ItemLines (carry flags)
            // …inside BuildPayslipModelAsync (after you loaded compFlags) …
            var items = reg.Items
                .OrderBy(i => i.Id)
                .Select(i =>
                {
                    var flags = compFlags.TryGetValue(i.ComponentId, out var f)
                        ? f
                        : (IsAdd: i.Amount >= 0m, IsDeduct: i.Amount < 0m);
                    return new PayslipViewDto.ItemLine
                    {
                        ComponentId = i.ComponentId,
                        Name = i.ComponentName ?? $"Comp-{i.ComponentId}",
                        Amount = i.Amount,
                        IsManual = i.IsManual,
                        IsAdd = flags.IsAdd,
                        IsDeduct = flags.IsDeduct,
                        Ytd = i.Amount * 12m
                    };
                })
                .ToList();

            // 5) find optional Gross/Net components by name (display)
            var gross = items.FirstOrDefault(x => string.Equals(x.Name, "Gross Salary", StringComparison.OrdinalIgnoreCase));
            var net = items.FirstOrDefault(x => string.Equals(x.Name, "Net Salary", StringComparison.OrdinalIgnoreCase));
            // 6) split into Earnings vs Deductions
            var earnings = items.Where(x => x.IsAdd && !string.Equals(x.Name, "Gross Salary", StringComparison.OrdinalIgnoreCase)
                                                 && !string.Equals(x.Name, "Net Salary", StringComparison.OrdinalIgnoreCase))
                                .ToList();
            var deductions = items.Where(x => x.IsDeduct && !string.Equals(x.Name, "Gross Salary", StringComparison.OrdinalIgnoreCase)
                                                      && !string.Equals(x.Name, "Net Salary", StringComparison.OrdinalIgnoreCase))
                                  .ToList();
            // Keep Adhoc lines as before (no YTD):
            if (reg.AdhocEarnings > 0)
                earnings.Add(new PayslipViewDto.ItemLine { ComponentId = 0, Name = "Adhoc Earnings", Amount = reg.AdhocEarnings, IsAdd = true, IsDeduct = false, Ytd = null });
            if (reg.AdhocDeductions > 0)
                deductions.Add(new PayslipViewDto.ItemLine { ComponentId = 0, Name = "Adhoc Deductions", Amount = reg.AdhocDeductions, IsAdd = false, IsDeduct = true, Ytd = null });
            // 8) compute sums for display
            decimal sumEarn = earnings.Sum(x => x.Amount) + (gross != null ? 0 : 0);
            decimal sumDed = deductions.Sum(x => x.Amount);
            // 9) format personal fields
            string doj = reg.DateOfJoining.HasValue ? reg.DateOfJoining.Value.ToString("dd MMM yyyy") : string.Empty;
            string gender = reg.Gender ?? string.Empty;
            // 10) build view model
            var vm = new PayslipViewDto
            {
                PayRegisterId = reg.Id,
                SchoolId = reg.SchoolId,
                UserId = reg.UserId,
                Year = reg.Year,
                Month = reg.Month,
                MonthName = new DateTime(reg.Year, reg.Month, 1).ToString("MMMM yyyy"),
                GeneratedOn = DateTime.UtcNow.ToString("dd MMM yyyy"),
                FinancialYear = ComputeFinancialYear(reg.Year, reg.Month),
                EmployeeId = reg.EmployeeId,
                FirstName = reg.FirstName,
                MiddleName = reg.MiddleName ?? string.Empty,
                LastName = reg.LastName,
                Department = reg.Department,
                Designation = reg.Designation,
                DateOfJoining = doj,
                Gender = gender,
                PanNumber = reg.PanNumber,
                PFNo = reg.PFNo,
                ESINo = reg.ESINo,
                BankAccountHolderName = reg.BankAccountHolderName,
                BankAccountNumber = reg.BankAccountNumber,
                BankName = reg.BankName,
                BranchName = reg.BranchName,
                IfscCode = reg.IfscCode,
                NoOfDaysInMonth = reg.NoOfDaysInMonth,
                NoOfWorkingDays = reg.NoOfWorkingDays,
                WfoCount = reg.WfoCount,
                LopDays = reg.LopDays,
                NetSalary = reg.NetSalary,
                AdhocEarnings = reg.AdhocEarnings,
                AdhocDeductions = reg.AdhocDeductions,
                NetPay = reg.NetPay,
                NetPayInWords = NumberToWordsINR(reg.NetPay),
                GrossLine = gross,
                NetLine = net,
                OtherItems = items.Where(x => !string.Equals(x.Name, "Gross Salary", StringComparison.OrdinalIgnoreCase)
                                           && !string.Equals(x.Name, "Net Salary", StringComparison.OrdinalIgnoreCase)).ToList(),
                // NEW: school header
                SchoolName = school?.SchoolName ?? string.Empty,
                SchoolLogoUrl = absoluteLogo,
                SchoolAddressLine = schoolAddressLine,
                // NEW: split collections
                EarningItems = earnings,
                DeductionItems = deductions
            };
            return vm;
        }
        private async Task<byte[]> GeneratePayslipPdfAsync(PayslipViewDto vm, CancellationToken ct)
        {
            _logger.LogInformation("PayslipPdf.Generate for PayRegisterId={Id}, user={UserId}, month={Month}/{Year}",
                vm.PayRegisterId, vm.UserId, vm.Month, vm.Year);

            try
            {
                using var stream = new MemoryStream();
                using var writer = new PdfWriter(stream);
                using var pdf = new PdfDocument(writer);
                using var doc = new Document(pdf);
                doc.SetMargins(30, 30, 30, 30);

                var headerFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);
                var bodyFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

   /* --------------------------------------------------------------
   1. HEADER: LOGO (CENTERED) + SCHOOL NAME & ADDRESS (CENTERED BELOW)
   -------------------------------------------------------------- */
                var headerTable = new Table(UnitValue.CreatePercentArray(new float[] { 100 }))
                    .UseAllAvailableWidth()
                    .SetBorder(Border.NO_BORDER)
                    .SetMarginBottom(10)
                    .SetTextAlignment(TextAlignment.CENTER);   // <-- whole block centered

                var centerCell = new Cell().SetBorder(Border.NO_BORDER).SetTextAlignment(TextAlignment.CENTER);

                /* ---- LOGO (centered) ---- */
                if (!string.IsNullOrWhiteSpace(vm.SchoolLogoUrl))
                {
                    try
                    {
                        var imgData = ImageDataFactory.Create(vm.SchoolLogoUrl);
                        var img = new Image(imgData)
                            .ScaleToFit(120, 60)               // adjust size as needed
                            .SetAutoScale(false)
                            .SetHorizontalAlignment(HorizontalAlignment.CENTER);
                        centerCell.Add(img);
                    }
                    catch (Exception exLogo)
                    {
                        _logger.LogWarning(exLogo, "PayslipPdf: logo load failed from {Url}", vm.SchoolLogoUrl);
                    }
                }

                /* ---- SCHOOL NAME (centered, below logo) ---- */
                if (!string.IsNullOrWhiteSpace(vm.SchoolName))
                {
                    centerCell.Add(new Paragraph(vm.SchoolName)
                        .SetFont(headerFont)
                        .SetFontSize(16)
                        .SetBold()
                        .SetMarginTop(4));
                }

                /* ---- ADDRESS LINE (centered, below name) ---- */
                if (!string.IsNullOrWhiteSpace(vm.SchoolAddressLine))
                {
                    centerCell.Add(new Paragraph(vm.SchoolAddressLine)
                        .SetFont(bodyFont)
                        .SetFontSize(9)
                        .SetFontColor(ColorConstants.DARK_GRAY)
                        .SetMarginTop(2));
                }

                headerTable.AddCell(centerCell);
                doc.Add(headerTable);
                /* --------------------------------------------------------------
                   2. PAYSLIP TITLE
                   -------------------------------------------------------------- */
                doc.Add(new Paragraph($"Pay Slip for the month of {vm.MonthName}")
                    .SetFont(headerFont)
                    .SetFontSize(12)
                    .SetTextAlignment(TextAlignment.CENTER)
                    .SetMarginTop(6));

                /* --------------------------------------------------------------
                   3. EMPLOYEE DETAILS GRID
                   -------------------------------------------------------------- */
                var id = new Table(new float[] { 25, 25, 25, 25 })
                    .UseAllAvailableWidth()
                    .SetMarginTop(12);

                void Row(string l1, string v1, string l2, string v2)
                {
                    id.AddCell(H(l1)); id.AddCell(V(v1));
                    id.AddCell(H(l2)); id.AddCell(V(v2));
                }

                var fullName = $"{vm.FirstName} {vm.MiddleName} {vm.LastName}".Trim();
                Row("Employee Code", vm.EmployeeId ?? "", "Financial Year", vm.FinancialYear);
                Row("Name", fullName, "Assessment Year", vm.Year.ToString());
                Row("Designation", vm.Designation ?? "", "PAN Number", vm.PanNumber ?? "");
                Row("Date of Joining", vm.DateOfJoining ?? "", "PF Number", vm.PFNo ?? "");
                Row("Gender", vm.Gender ?? "", "ESI Number", vm.ESINo ?? "");
                Row("Bank Name", vm.BankName ?? "", "Total No. of Days", vm.NoOfDaysInMonth.ToString());
                Row("Bank A/C Number", vm.BankAccountNumber ?? "", "No. of Days Paid", vm.NoOfWorkingDays.ToString());
                Row("IFSC Code", vm.IfscCode ?? "", "Loss of Pay", vm.LopDays.ToString("0.##"));

                doc.Add(id);

                /* --------------------------------------------------------------
                   4. EARNINGS vs DEDUCTIONS – NO YTD
                   -------------------------------------------------------------- */
                var cols = new float[] { 55, 25, 55, 25 }; // Name | Amount | Name | Amount
                var tab = new Table(cols).UseAllAvailableWidth().SetMarginTop(12);

                tab.AddHeaderCell(TH("Earnings"));
                tab.AddHeaderCell(TH("Amount", TextAlignment.RIGHT));
                tab.AddHeaderCell(TH("Deductions"));
                tab.AddHeaderCell(TH("Amount", TextAlignment.RIGHT));

                decimal grossEarn = vm.EarningItems.Sum(x => x.Amount);
                decimal grossDed = vm.DeductionItems.Sum(x => x.Amount);

                int rowsCount = Math.Max(vm.EarningItems.Count, vm.DeductionItems.Count);
                for (int i = 0; i < rowsCount; i++)
                {
                    var e = i < vm.EarningItems.Count ? vm.EarningItems[i] : null;
                    var d = i < vm.DeductionItems.Count ? vm.DeductionItems[i] : null;

                    tab.AddCell(TD(e?.Name ?? ""));
                    tab.AddCell(TD(e?.Amount.ToString("0.00") ?? "", TextAlignment.RIGHT));
                    tab.AddCell(TD(d?.Name ?? ""));
                    tab.AddCell(TD(d?.Amount.ToString("0.00") ?? "", TextAlignment.RIGHT));
                }

                // Totals
                tab.AddCell(TF("Gross Earnings"));
                tab.AddCell(TF(grossEarn.ToString("0.00"), TextAlignment.RIGHT));
                tab.AddCell(TF("Gross Deductions"));
                tab.AddCell(TF(grossDed.ToString("0.00"), TextAlignment.RIGHT));

                // Net Pay
                tab.AddCell(new Cell(1, 4)
                    .SetBorder(new SolidBorder(ColorConstants.DARK_GRAY, 0.8f))
                    .Add(new Paragraph($"Net Pay : ₹ {vm.NetPay:0.00}")
                        .SetFont(headerFont)
                        .SetFontSize(11)
                        .SetTextAlignment(TextAlignment.RIGHT)
                        .SetMarginRight(6)));

                doc.Add(tab);

                /* --------------------------------------------------------------
                   5. IN WORDS & DISCLAIMER
                   -------------------------------------------------------------- */
                doc.Add(new Paragraph($"In words: {vm.NetPayInWords}")
                    .SetFont(bodyFont)
                    .SetFontSize(10)
                    .SetItalic()
                    .SetTextAlignment(TextAlignment.CENTER)
                    .SetMarginTop(6));

                doc.Add(new Paragraph("*This certificate is computer generated and it does not require any signature and stamp in original*")
                    .SetFont(bodyFont)
                    .SetFontSize(9)
                    .SetFontColor(ColorConstants.DARK_GRAY)
                    .SetTextAlignment(TextAlignment.CENTER)
                    .SetMarginTop(12));

                /* --------------------------------------------------------------
                   6. CELL HELPERS
                   -------------------------------------------------------------- */
                Cell H(string t) => new Cell()
                    .SetPadding(4)
                    .SetBackgroundColor(ColorConstants.LIGHT_GRAY, .35f)
                    .SetBorder(new SolidBorder(ColorConstants.GRAY, .6f))
                    .Add(new Paragraph(t).SetFont(headerFont).SetFontSize(9));

                Cell V(string t) => new Cell()
                    .SetPadding(4)
                    .SetBorder(new SolidBorder(ColorConstants.LIGHT_GRAY, .5f))
                    .Add(new Paragraph(t ?? "").SetFont(bodyFont).SetFontSize(9));

                Cell TH(string t, TextAlignment align = TextAlignment.LEFT) => new Cell()
                    .SetPadding(5)
                    .SetBackgroundColor(ColorConstants.LIGHT_GRAY, .35f)
                    .SetBorder(new SolidBorder(ColorConstants.GRAY, .6f))
                    .SetTextAlignment(align)
                    .Add(new Paragraph(t).SetFont(headerFont).SetFontSize(10));

                Cell TD(string t, TextAlignment align = TextAlignment.LEFT) => new Cell()
                    .SetPadding(5)
                    .SetBorder(new SolidBorder(ColorConstants.LIGHT_GRAY, .5f))
                    .SetTextAlignment(align)
                    .Add(new Paragraph(t ?? "").SetFont(bodyFont).SetFontSize(10));

                Cell TF(string t, TextAlignment align = TextAlignment.LEFT) => new Cell()
                    .SetPadding(5)
                    .SetBorder(new SolidBorder(ColorConstants.GRAY, .8f))
                    .SetTextAlignment(align)
                    .Add(new Paragraph(t).SetFont(headerFont).SetFontSize(10));

                doc.Close();
                return stream.ToArray();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PayslipPdf.Generate failed for PayRegisterId={Id}, user={UserId}",
                    vm.PayRegisterId, vm.UserId);
                throw;
            }
        }
        public async Task<Result<byte[]>> GeneratePayslipAsync(Guid userId, int schoolId, int year, int month, CancellationToken ct = default)
        {
            using var scope = _logger.BeginScope(new Dictionary<string, object?>
            {
                ["UserId"] = userId,
                ["SchoolId"] = schoolId,
                ["Year"] = year,
                ["Month"] = month

            });
            try
            {
                // Load the pay register to check NetPay
                var pr = await _db.PayRegisters.AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.UserId == userId &&
                        x.SchoolId == schoolId &&
                        x.Year == year &&
                        x.Month == month, ct);
                if (pr is null)
                {
                    _logger.LogInformation("Payslip: no PayRegister found for period");
                    return new Result<byte[]>
                    {
                        Success = false,
                        Data = Array.Empty<byte>(),
                        Message = "No pay register data found for the given inputs.",
                        StatusCode = "404"
                    };
                }
                if (pr.NetPay <= 0m)
                {
                    _logger.LogWarning("Payslip blocked: NetPay is 0 or negative for period");
                    return new Result<byte[]>
                    {
                        Success = false,
                        Data = Array.Empty<byte>(),
                        Message = "Payslip cannot be generated because Net Pay is 0 for this period. Please calculate payroll first.",
                        StatusCode = "400"
                    };
                }
                var vm = await BuildPayslipModelAsync(userId, schoolId, year, month, ct);
                if (vm is null)
                {
                    _logger.LogWarning("Payslip: view model build returned null");
                    return new Result<byte[]>
                    {
                        Success = false,
                        Data = Array.Empty<byte>(),
                        Message = "No pay register data found for the given inputs.",
                        StatusCode = "404"
                    };
                }
                var pdf = await GeneratePayslipPdfAsync(vm, ct);
                _logger.LogInformation("Payslip generated successfully (bytes={Bytes})", pdf?.Length ?? 0);
                return new Result<byte[]>
                {
                    Success = true,
                    Data = pdf ?? Array.Empty<byte>(),
                    Message = "Payslip generated",
                    StatusCode = "200"
                };
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("Payslip generation cancelled");
                return new Result<byte[]>
                {
                    Success = false,
                    Data = Array.Empty<byte>(),
                    Message = "Request cancelled.",
                    StatusCode = "499"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Payslip generation failed");
                return new Result<byte[]>
                {
                    Success = false,
                    Data = Array.Empty<byte>(),
                    Message = "An unexpected error occurred while generating the payslip.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }
        public async Task<Result<IEnumerable<PayRegisterRowDto>>> GetBySchoolAsync(int schoolId, int year, int month)
        {
            _logger.LogInformation("PayRegister.GetBySchool: school={SchoolId}, {Month}/{Year}", schoolId, month, year);
            try
            {
                // 0) Resolve period bounds
                var periodStart = new DateTime(year, month, 1);                  // FIX: new
                var periodEnd = periodStart.AddMonths(1).AddDays(-1);          // FIX: new

                // 1) Salary Revisions (this guarantees rows)  -- keep old call
                var revRes = await _revisionSvc.GetAllBySchoolAsync(schoolId, year, month);
                // If your revision service fails, we still continue using DB directly

                // Load revisions directly but consider effective date <= periodEnd
                var revisions = await _db.SalaryRevisions
                    .AsNoTracking()
                    .Include(r => r.Items)
                    .Where(r => r.SchoolId == schoolId /* existing constraint */)
                    .ToListAsync();

                // 2) SMS Active users (source of truth for "Active")
                var usersRes = await _userClient.GetAsync<Result<List<UserResponse>>>(
                    $"{ApiConstants.GetAllUsers}/{schoolId}/?statusFilter=0");
                var smsUsers = usersRes?.Data ?? new List<UserResponse>();
                var smsById = smsUsers
                    .Where(u => u.Id.HasValue && u.Status == UserStatus.Active)
                    .ToDictionary(u => u.Id!.Value, u => u);

                // 2.1) Load ACTIVE salary assignments effective on/before period end
                var assignments = await _db.AssignSalaryStructures
                    .AsNoTracking()
                    .Where(a => a.SchoolId == schoolId
                                && a.IsActive
                                && a.EffectiveFrom <= periodEnd)                // FIX: relevant to the month
                    .ToListAsync();

                // target users = Active + (have a revision OR an assignment)
                var revUserIds = revisions.Where(r => r.UserId != Guid.Empty)
                                          .Select(r => r.UserId)
                                          .Distinct()
                                          .ToHashSet();

                var assignedUserIds = assignments.Select(a => a.UserId)
                                                 .Where(id => id != Guid.Empty)
                                                 .Distinct()
                                                 .ToHashSet();

                // Only Active users from SMS
                var targetUserIds = new HashSet<Guid>(
                    revUserIds.Concat(assignedUserIds)
                              .Where(id => smsById.ContainsKey(id)));          // FIX: Active gating up front

                if (targetUserIds.Count == 0)
                {
                    return new Result<IEnumerable<PayRegisterRowDto>>
                    {
                        Success = true,
                        Data = Enumerable.Empty<PayRegisterRowDto>(),
                        Message = "No active users with salary revision/assignment for this period.",
                        StatusCode = "200"
                    };
                }

                // 3) Attendance caches scoped to target users
                var attMap = await _db.PayrollAttendances
                    .Where(a => targetUserIds.Contains(a.UserId) && a.Year == year && a.Month == month)
                    .GroupBy(a => a.UserId)
                    .ToDictionaryAsync(
                        g => g.Key,
                        g => new { Wfo = g.Sum(x => x.WfoCount), Lop = g.Sum(x => x.LopDays) }
                    );

                // Working days from Punch (distinct "Present" days)
                var workingDaysMap = await _db.Punches
                    .Where(p => targetUserIds.Contains(p.UserId)
                                && p.Status == PunchStatus.P
                                && (
                                       (p.FirstClockInTime >= periodStart && p.FirstClockInTime < periodEnd.AddDays(1))
                                    || (p.FirstClockOutTime >= periodStart && p.FirstClockOutTime < periodEnd.AddDays(1))
                                    || (p.SecondClockInTime >= periodStart && p.SecondClockInTime < periodEnd.AddDays(1))
                                    || (p.SecondClockOutTime >= periodStart && p.SecondClockOutTime < periodEnd.AddDays(1))
                                ))
                    .Select(p => new
                    {
                        p.UserId,
                        Day = ((p.FirstClockInTime
                                ?? p.SecondClockInTime
                                ?? p.FirstClockOutTime
                                ?? p.SecondClockOutTime)!.Value.Date)
                    })
                    .GroupBy(x => x.UserId)
                    .Select(g => new { g.Key, Days = g.Select(x => x.Day).Distinct().Count() })
                    .ToDictionaryAsync(x => x.Key, x => x.Days);

                // 4) PAN/Bank caches
                var panMap = await _db.IdProofs
                    .Where(p => targetUserIds.Contains(p.UserId))
                    .GroupBy(p => p.UserId)
                    .ToDictionaryAsync(
                        g => g.Key,
                        g => g.OrderByDescending(x => x.Id).First().DocumentNumber ?? ""
                    );
                var bankMap = await _db.BankAccounts
                    .Where(b => b.UserId.HasValue && targetUserIds.Contains(b.UserId!.Value))
                    .GroupBy(b => b.UserId!.Value)
                    .ToDictionaryAsync(
                        g => g.Key,
                        g => g.OrderByDescending(x => x.Id).FirstOrDefault()
                    );

                // 5) Component add/deduct flags (for both revision- and structure-based builds)
                var compFlags = await _db.SalaryComponents
                    .AsNoTracking()
                    .Where(c => c.SchoolId == schoolId)
                    .Select(c => new { c.Id, c.IsAdd, c.IsDeduct })
                    .ToDictionaryAsync(x => x.Id, x => (x.IsAdd, x.IsDeduct));

                // 6) Build latest applicable revision per user (<= periodEnd) if present
                var revByUser = revisions
                    .Where(r => r.UserId != Guid.Empty)
                    .GroupBy(r => r.UserId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.OrderByDescending(r =>
                                r.GetType().GetProperty("EffectiveFrom") != null
                                    ? (DateTime?)(r.GetType().GetProperty("EffectiveFrom")!.GetValue(r) ?? DateTime.MinValue)
                                    : (DateTime?)DateTime.MinValue)
                              .ThenByDescending(r => r.Id)
                              .First()
                    );

                // Build assignments map (latest effective <= periodEnd)
                var assignByUser = assignments
                    .GroupBy(a => a.UserId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Where(a => a.EffectiveFrom <= periodEnd)
                              .OrderByDescending(a => a.EffectiveFrom)
                              .ThenByDescending(a => a.Id)
                              .First()
                    );

                var rows = new List<PayRegisterRowDto>();
                var daysInMonth = DateTime.DaysInMonth(year, month);

                foreach (var userId in targetUserIds)
                {
                    // SMS user
                    smsById.TryGetValue(userId, out var u);

                    // Choose source: prefer revision (if any), otherwise assignment
                    revByUser.TryGetValue(userId, out var rev);
                    assignByUser.TryGetValue(userId, out var asg);

                    // Build items from chosen source
                    List<PayRegisterItem> components;

                    if (rev != null && (rev.Items?.Count > 0))
                    {
                        components = rev.Items.Select(it => new PayRegisterItem
                        {
                            ComponentId = it.ComponentId,
                            ComponentName = it.ComponentName ?? string.Empty,
                            Amount = it.Amount,
                            IsManual = it.IsManual,
                            IsAdd = it.IsAdd,
                            IsDeduct = it.IsDeduct
                        }).ToList();
                    }
                    else if (asg != null)
                    {
                        // Load the salary structure items for the assignment
                        // (Assumes links: AssignSalaryStructures -> SalaryStructure -> Items -> Component)
                        var structure = await _db.SalaryStructures
                            .AsNoTracking()
                            .Include(s => s.Items).ThenInclude(i => i.Component)
                            .FirstOrDefaultAsync(s => s.Id == asg.StructureId);

                        components = (structure?.Items ?? new List<SalaryStructureItem>())
                            .Select(i => new PayRegisterItem
                            {
                                ComponentId = i.ComponentId,
                                ComponentName = i.Component?.ComponentName ?? $"Comp-{i.ComponentId}",
                                Amount = i.Amount,
                                IsManual = i.IsManual,
                                IsAdd = compFlags.TryGetValue(i.ComponentId, out var f) && f.IsAdd,
                                IsDeduct = compFlags.TryGetValue(i.ComponentId, out var f2) && f2.IsDeduct
                            })
                            .ToList();
                    }
                    else
                    {
                        // No revision and no assignment (should be rare since we filtered), skip
                        continue;
                    }

                    // Net salary from a specific "Net Salary" line or sum
                    var norm = new Func<string, string>(s => new string((s ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray()));
                    var netLine = components.Select(c => new { Item = c, Key = norm(c.ComponentName) })
                                            .FirstOrDefault(x => x.Key == "netsalary")?.Item;
                    var netSalary = netLine != null ? netLine.Amount : components.Sum(c => c.Amount);

                    // Attendance/working day data
                    attMap.TryGetValue(userId, out var attAgg);
                    var wfo = attAgg?.Wfo ?? 0;
                    var lop = attAgg?.Lop ?? 0m;
                    var workingDays = workingDaysMap.TryGetValue(userId, out var wd) ? wd : 0;

                    // Adhoc for the month
                    var adhoc = await _db.Adhocs
                        .Where(a => a.UserId == userId && a.SchoolId == schoolId && a.Year == year && a.Month == month)
                        .GroupBy(a => 1)
                        .Select(g => new {
                            Earn = g.Where(x => x.CmpType == AdhocComponentType.Earning).Sum(x => (decimal?)x.Amount) ?? 0m,
                            Ded = g.Where(x => x.CmpType == AdhocComponentType.Deduction).Sum(x => (decimal?)x.Amount) ?? 0m
                        })
                        .FirstOrDefaultAsync() ?? new { Earn = 0m, Ded = 0m };

                    // Upsert PayRegister (existing logic retained)
                    var existing = await _db.PayRegisters
                        .Include(x => x.Items)
                        .FirstOrDefaultAsync(x => x.UserId == userId && x.Year == year && x.Month == month);

                    if (existing == null)
                    {
                        existing = new PayRegister
                        {
                            SchoolId = schoolId,
                            UserId = userId,
                            Year = year,
                            Month = month,
                            EmployeeId = u?.employeeId ?? string.Empty,
                            FirstName = u?.FirstName ?? string.Empty,
                            MiddleName = u?.MiddleName ?? string.Empty,
                            LastName = u?.LastName ?? string.Empty,
                            Department = u?.DepartmentName ?? string.Empty,
                            Designation = u?.DesignationName ?? string.Empty,
                            DateOfJoining = u?.DateOfJoin,
                            Gender = u?.Gender,
                            NoOfDaysInMonth = daysInMonth,
                            NoOfWorkingDays = workingDays,
                            WfoCount = wfo,
                            LopDays = lop,
                            NetSalary = netSalary,
                            AdhocEarnings = adhoc.Earn,
                            AdhocDeductions = adhoc.Ded,
                            PayoutStatus = PayrollPayoutStatus.Unpaid,
                            NetPay = 0m,
                            PayrollStatus = "Pending",
                            PanNumber = panMap.TryGetValue(userId, out var pno) ? pno : string.Empty,
                            BankAccountHolderName = bankMap.TryGetValue(userId, out var bank) ? bank?.AccountHolderName ?? "" : "",
                            BankAccountNumber = bankMap.TryGetValue(userId, out var bank2) ? bank2?.AccountNumber ?? "" : "",
                            BankName = bankMap.TryGetValue(userId, out var bank3) ? bank3?.BankName ?? "" : "",
                            BranchName = bankMap.TryGetValue(userId, out var bank4) ? bank4?.BranchName ?? "" : "",
                            IfscCode = bankMap.TryGetValue(userId, out var bank5) ? bank5?.IfscCode ?? "" : "",
                            ESINo = bankMap.TryGetValue(userId, out var bank6) ? bank6?.EsiNumber ?? "" : "",
                            PFNo = bankMap.TryGetValue(userId, out var bank7) ? bank7?.PfNumber ?? "" : "",
                            Items = components
                        };
                        _db.PayRegisters.Add(existing);
                    }
                    else
                    {
                        // Update header and items (retain prior gating for NetPay/Status)
                        existing.EmployeeId = u?.employeeId ?? string.Empty;
                        existing.FirstName = u?.FirstName ?? string.Empty;
                        existing.MiddleName = u?.MiddleName ?? string.Empty;
                        existing.LastName = u?.LastName ?? string.Empty;
                        existing.Department = u?.DepartmentName ?? string.Empty;
                        existing.Designation = u?.DesignationName ?? string.Empty;
                        existing.DateOfJoining = u?.DateOfJoin;
                        existing.Gender = u?.Gender ?? string.Empty;
                        existing.NoOfDaysInMonth = daysInMonth;
                        existing.NoOfWorkingDays = workingDays;
                        existing.WfoCount = wfo;
                        existing.LopDays = lop;
                        existing.NetSalary = netSalary;
                        existing.AdhocEarnings = adhoc.Earn;
                        existing.AdhocDeductions = adhoc.Ded;
                        existing.PanNumber = panMap.TryGetValue(userId, out var pp) ? pp : string.Empty;

                        // Replace items
                        _db.PayRegisterItems.RemoveRange(existing.Items);
                        existing.Items = components;
                        _db.PayRegisters.Update(existing);
                    }

                    await _db.SaveChangesAsync();

                    // Visibility: Active users only (already enforced by targetUserIds)
                    var showNetPay =
                        string.Equals(existing.PayrollStatus, "Calculated", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(existing.PayrollStatus, "Completed", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(existing.PayrollStatus, "Payroll Generated", StringComparison.OrdinalIgnoreCase);
                    var displayNetPay = showNetPay ? existing.NetPay : 0m;

                    rows.Add(new PayRegisterRowDto
                    {
                        Id = existing.Id,
                        SchoolId = existing.SchoolId,
                        UserId = userId,
                        Year = existing.Year,
                        Month = existing.Month,
                        FinancialYear = ComputeFinancialYear(existing.Year, existing.Month),
                        EmployeeId = existing.EmployeeId,
                        FirstName = existing.FirstName,
                        MiddleName = existing.MiddleName ?? string.Empty,
                        LastName = existing.LastName,
                        Department = existing.Department ?? string.Empty,
                        Designation = existing.Designation ?? string.Empty,
                        DateOfJoining = existing.DateOfJoining,
                        Gender = existing.Gender,
                        NoOfDaysInMonth = existing.NoOfDaysInMonth,
                        NoOfWorkingDays = existing.NoOfWorkingDays,
                        WfoCount = existing.WfoCount,
                        LopDays = existing.LopDays,
                        NetSalary = existing.NetSalary,
                        AdhocEarnings = existing.AdhocEarnings,
                        AdhocDeductions = existing.AdhocDeductions,
                        NetPay = displayNetPay,
                        PayrollStatus = existing.PayrollStatus,
                        PayoutStatus = existing.PayoutStatus.ToString(),
                        CanEditPayout =
                            string.Equals(existing.PayrollStatus, "Completed", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(existing.PayrollStatus, "Payroll Generated", StringComparison.OrdinalIgnoreCase),
                        PanNumber = existing.PanNumber ?? string.Empty,
                        BankAccountHolderName = existing.BankAccountHolderName ?? string.Empty,
                        BankAccountNumber = existing.BankAccountNumber ?? string.Empty,
                        BankName = existing.BankName ?? string.Empty,
                        BranchName = existing.BranchName ?? string.Empty,
                        IfscCode = existing.IfscCode ?? string.Empty,
                        ESINo = existing.ESINo ?? string.Empty,
                        PFNo = existing.PFNo ?? string.Empty,
                        Items = existing.Items
                            .OrderBy(i => i.ComponentId)
                            .Select(i =>
                            {
                                var flags = compFlags.TryGetValue(i.ComponentId, out var f)
                                    ? f
                                    : (IsAdd: false, IsDeduct: false);
                                return new PayRegisterItemDto
                                {
                                    ComponentId = i.ComponentId,
                                    ComponentName = i.ComponentName,
                                    Amount = i.Amount,
                                    IsManual = i.IsManual,
                                    IsAdd = flags.IsAdd,
                                    IsDeduct = flags.IsDeduct
                                };
                            })
                            .ToList()
                    });
                }

                // IMPORTANT: don't drop valid rows anymore just because Items==0
                var filteredRows = rows; // (kept in case of structures with zero default items)

                return new Result<IEnumerable<PayRegisterRowDto>>
                {
                    Success = true,
                    Data = filteredRows,
                    Message = "Pay register fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PayRegister.GetBySchool failed for school {SchoolId}", schoolId);
                return new Result<IEnumerable<PayRegisterRowDto>>
                {
                    Success = false,
                    Data = Enumerable.Empty<PayRegisterRowDto>(),
                    Message = "Error fetching pay register",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<PayRegisterDetailDto?>> GetByUserAsync(Guid userId, int year, int month)
        {
            try
            {
                var pr = await _db.PayRegisters
                    .AsNoTracking()
                    .Include(r => r.Items)
                    .FirstOrDefaultAsync(r => r.UserId == userId && r.Year == year && r.Month == month);
                if (pr == null)
                {
                    return new Result<PayRegisterDetailDto?>
                    {
                        Success = true,
                        Data = null,
                        Message = "No pay register row found for this user-month",
                        StatusCode = "200"
                    };
                }
                var periodStart = new DateTime(year, month, 1);
                var periodEnd = periodStart.AddMonths(1).AddDays(-1);
                var assignment = await _db.AssignSalaryStructures
                    .AsNoTracking()
                    .Where(a => a.UserId == userId && a.EffectiveFrom <= periodEnd)
                    .OrderByDescending(a => a.EffectiveFrom)
                    .FirstOrDefaultAsync();
                // --- NEW: load IsAdd/IsDeduct flags from SalaryComponents for the items in this register
                var compIds = pr.Items?.Select(i => i.ComponentId).Distinct().ToList() ?? new List<int>();
                var compFlags = await _db.SalaryComponents
                    .AsNoTracking()
                    .Where(c => c.SchoolId == pr.SchoolId && compIds.Contains(c.Id))
                    .Select(c => new { c.Id, c.IsAdd, c.IsDeduct, c.IsNet })
                    .ToDictionaryAsync(c => c.Id, c => (c.IsAdd, c.IsDeduct, c.IsNet));
                return new Result<PayRegisterDetailDto?>
                {
                    Success = true,
                    StatusCode = "200",
                    Message = "Pay register fetched",
                    Data = new PayRegisterDetailDto
                    {
                        Id = pr.Id,
                        SchoolId = pr.SchoolId,
                        UserId = pr.UserId,
                        Year = pr.Year,
                        Month = pr.Month,
                        EffectiveFrom = assignment?.EffectiveFrom ?? periodStart,
                        FinancialYear = ComputeFinancialYear(pr.Year, pr.Month),
                        EmployeeId = pr.EmployeeId,
                        FirstName = pr.FirstName,
                        MiddleName = pr.MiddleName ?? "",
                        LastName = pr.LastName,
                        Department = pr.Department ?? "",
                        Designation = pr.Designation ?? "",
                        DateOfJoining = pr.DateOfJoining,
                        Gender = pr.Gender,
                        NoOfDaysInMonth = pr.NoOfDaysInMonth,
                        NoOfWorkingDays = pr.NoOfWorkingDays,
                        WfoCount = pr.WfoCount,
                        LopDays = pr.LopDays,
                        NetSalary = pr.NetSalary,
                        AdhocEarnings = pr.AdhocEarnings,
                        AdhocDeductions = pr.AdhocDeductions,
                        NetPay = pr.NetPay,
                        PayrollStatus = pr.PayrollStatus,
                        PanNumber = pr.PanNumber ?? "",
                        BankAccountHolderName = pr.BankAccountHolderName ?? "",
                        BankAccountNumber = pr.BankAccountNumber ?? "",
                        BankName = pr.BankName ?? "",
                        BranchName = pr.BranchName ?? "",
                        IfscCode = pr.IfscCode ?? "",
                        ESINo = pr.ESINo ?? "",
                        PFNo = pr.PFNo ?? "",
                        Items = pr.Items.Select(i =>
                        {
                            var flags = compFlags.TryGetValue(i.ComponentId, out var f)
                                ? f
                                : (IsAdd: false, IsDeduct: false, IsNet: false);
                            return new PayRegisterItemDto
                            {
                                ComponentId = i.ComponentId,
                                ComponentName = i.ComponentName,
                                Amount = i.Amount,
                                IsManual = i.IsManual,
                                IsAdd = flags.IsAdd,
                                IsDeduct = flags.IsDeduct
                            };
                        }).ToList()
                    }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PayRegister.GetByUser failed for user {UserId}", userId);
                return new Result<PayRegisterDetailDto?>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching pay register",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }
        private const string StatusPending = "Pending";
        private const string StatusCalculated = "Calculated";
        private const string StatusCompleted = "Completed";
        private const string StatusGenerated = "Payroll Generated";
        private static decimal ComputeNetPay(PayRegister pr)
        {
            // 🚫 If there are zero working days, don't pay anything.
            // (Prevents the old fallback from paying full NetSalary.)
            if (pr.NoOfWorkingDays <= 0)
                return 0m;
            // If month length is unknown, keep old behavior (no LOP proration possible)
            if (pr.NoOfDaysInMonth <= 0)
                return pr.NetSalary + pr.AdhocEarnings - pr.AdhocDeductions;
            var perDay = pr.NetSalary / pr.NoOfDaysInMonth;
            // Prefer working-day proration when available (> 0)
            decimal paidDays = (decimal)pr.NoOfWorkingDays - (pr.LopDays < 0 ? 0m : pr.LopDays);
            if (paidDays < 0m) paidDays = 0m;
            var daysInMonthDec = (decimal)pr.NoOfDaysInMonth;
            if (paidDays > daysInMonthDec) paidDays = daysInMonthDec;
            return Math.Round((perDay * paidDays) + pr.AdhocEarnings - pr.AdhocDeductions, 2, MidpointRounding.AwayFromZero);
        }
        public async Task<int> CalculateByIdsAsync(int schoolId, int year, int month, IEnumerable<int> payRegisterIds)
        {
            var ids = (payRegisterIds ?? Array.Empty<int>()).Distinct().ToList();
            if (ids.Count == 0) return 0;
            var baseQuery = _db.PayRegisters
                .Where(r => r.SchoolId == schoolId && r.Year == year && r.Month == month && ids.Contains(r.Id));
            var eligible = await baseQuery
                .Where(pr => _db.AssignSalaryStructures.Any(a => a.UserId == pr.UserId && a.IsActive))
                .ToListAsync();
            var missing = await baseQuery
                .Where(pr => !_db.AssignSalaryStructures.Any(a => a.UserId == pr.UserId && a.IsActive))
                .Select(pr => new { pr.Id, pr.UserId, pr.FirstName, pr.LastName, pr.EmployeeId })
                .ToListAsync();
            if (eligible.Count == 0) return 0;
            foreach (var pr in eligible)
            {
                if (pr.NoOfWorkingDays <= 0)
                {

                    pr.NetPay = 0m;
                    pr.PayrollStatus = StatusPending;
                }
                else
                {
                    pr.NetPay = ComputeNetPay(pr);
                    pr.PayrollStatus = StatusCalculated;
                }
                pr.UpdatedAtUtc = DateTime.UtcNow;
            }
            if (missing.Count > 0)
                _logger.LogWarning("Skipped {Count} users without SalaryStructure: {@Missing}", missing.Count, missing);
            return await _db.SaveChangesAsync();
        }
        public async Task<int> RevertByIdsAsync(int schoolId, int year, int month, IEnumerable<int> payRegisterIds)
        {
            var ids = (payRegisterIds ?? Array.Empty<int>()).Distinct().ToList();
            if (ids.Count == 0) return 0;
            try
            {
                // Ensure entities are tracked
                var set = await _db.PayRegisters
                    .AsTracking() // <- important if your context defaults to NoTracking
                    .Where(r => r.SchoolId == schoolId && r.Year == year && r.Month == month && ids.Contains(r.Id))
                    .ToListAsync();
                if (set.Count == 0) return 0;
                foreach (var pr in set)
                {
                    pr.NetPay = 0m;
                    pr.PayrollStatus = "Pending";
                    pr.UpdatedAtUtc = DateTime.UtcNow;
                }
                // If you can't guarantee tracking, uncomment this:
                // _db.PayRegisters.UpdateRange(set);
                return await _db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RevertByIdsAsync failed for school {SchoolId}, {Year}-{Month}", schoolId, year, month);
                return 0; // or rethrow if you prefer to bubble the error
            }
        }
        public async Task<(int updated, int skipped)> RunPayrollByIdsAsync(int schoolId, int year, int month, IEnumerable<int> payRegisterIds)
        {
            var ids = (payRegisterIds ?? Array.Empty<int>()).Distinct().ToList();
            if (ids.Count == 0) return (0, 0);
            // Load as tracking to persist changes
            var rows = await _db.PayRegisters
                .AsTracking()
                .Where(r => r.SchoolId == schoolId && r.Year == year && r.Month == month && ids.Contains(r.Id))
                .ToListAsync();
            int updated = 0, skipped = 0;
            foreach (var pr in rows)
            {
                if (string.Equals(pr.PayrollStatus, StatusCalculated, StringComparison.OrdinalIgnoreCase))
                {
                    pr.PayrollStatus = StatusCompleted;
                    pr.UpdatedAtUtc = DateTime.UtcNow;
                    updated++;
                }
                else
                {
                    skipped++; // not in Calculated, leave untouched
                }
            }
            if (updated > 0) await _db.SaveChangesAsync();
            return (updated, skipped);
        }
        //private static PayrollPayoutStatus MapToPayroll(PayrollPayoutStatus src) =>
        //Enum.TryParse<PayrollPayoutStatus>(src.ToString(), true, out var dst)
        //? dst
        //: PayrollPayoutStatus.Unpaid;
        private static bool TryParsePayoutStatusFlexible(string? input, out PayrollPayoutStatus status)
        {
            status = PayrollPayoutStatus.Unpaid;
            if (string.IsNullOrWhiteSpace(input))
                return false;
            var s = input.Trim();
            // Accept numeric 0/1 (and any valid enum underlying integer)
            if (int.TryParse(s, out var n) && Enum.IsDefined(typeof(PayrollPayoutStatus), n))
            {
                status = (PayrollPayoutStatus)n;
                return true;
            }
            // Accept textual names, case-insensitive, with spaces allowed
            // e.g., "paid", "unpaid"
            return Enum.TryParse<PayrollPayoutStatus>(s, ignoreCase: true, out status);
        }
        public async Task<(int updated, int skipped)> SetPayoutStatusByIdsAsync(
            int schoolId, int year, int month, IEnumerable<int> payRegisterIds, string payoutStatus)
        {
            // Normalize input IDs
            var ids = (payRegisterIds ?? Enumerable.Empty<int>()).Distinct().ToList();
            if (ids.Count == 0) return (0, 0);
            // Flexible parse: supports "Paid"/"Unpaid", "paid", "1", "0"
            if (!TryParsePayoutStatusFlexible(payoutStatus, out var newStatus))
                throw new InvalidOperationException("PayoutStatus must be Paid/Unpaid or 1/0.");
            // Pull target rows for this period & school
            var rows = await _db.PayRegisters
                .AsTracking()
                .Where(r => r.SchoolId == schoolId &&
                            r.Year == year &&
                            r.Month == month &&
                            ids.Contains(r.Id))
                .ToListAsync();
            int updated = 0, skipped = 0;
            // Loosen gating to include 'Calculated' as well (in addition to 'Completed' & 'Payroll Generated')
            foreach (var row in rows)
            {
                var status = row.PayrollStatus ?? string.Empty;
                var canEdit =
                    status.Equals("Calculated", StringComparison.OrdinalIgnoreCase) ||
                    status.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
                    status.Equals("Payroll Generated", StringComparison.OrdinalIgnoreCase);
                if (canEdit)
                {
                    // Only update if it’s actually changing
                    if (!row.PayoutStatus.Equals(newStatus))
                    {
                        row.PayoutStatus = newStatus;
                        row.UpdatedAtUtc = DateTime.UtcNow;
                        updated++;
                    }
                    else
                    {
                        // No-op, but not an error
                        skipped++;
                    }
                }
                else
                {
                    // Still skip rows that are not in an editable payroll status
                    skipped++;
                }
            }
            if (updated > 0)
                await _db.SaveChangesAsync();
            return (updated, skipped);
        }
        public async Task<(int updated, int skipped)> GeneratePayslipByIdsAsync(int schoolId, int year, int month, IEnumerable<int> payRegisterIds)
        {
            var ids = (payRegisterIds ?? Array.Empty<int>()).Distinct().ToList();
            if (ids.Count == 0) return (0, 0);
            // Track the rows that we actually transition so we can email them afterward
            var rows = await _db.PayRegisters
                .AsTracking()
                .Where(r => r.SchoolId == schoolId && r.Year == year && r.Month == month && ids.Contains(r.Id))
                .ToListAsync();
            int updated = 0, skipped = 0;
            var transitioned = new List<PayRegister>();
            foreach (var pr in rows)
            {
                if (string.Equals(pr.PayrollStatus, StatusCompleted, StringComparison.OrdinalIgnoreCase))
                {
                    pr.PayrollStatus = StatusGenerated;
                    pr.UpdatedAtUtc = DateTime.UtcNow;
                    updated++;
                    transitioned.Add(pr);
                }
                else
                {
                    skipped++;
                }
            }
            if (updated > 0)
                await _db.SaveChangesAsync();
            if (updated > 0 && transitioned.Count > 0)
            {
                try
                {
                    // 1) Fetch users for the school to resolve personal emails
                    var usersRes = await _userClient.GetAsync<Result<List<UserResponse>>>(
                        $"{ApiConstants.GetAllUsers}/{schoolId}");
                    var users = usersRes?.Data ?? new List<UserResponse>();
                    var usersById = users
                        .Where(u => u.Id.HasValue)
                        .GroupBy(u => u.Id!.Value)
                        .ToDictionary(g => g.Key, g => g.First());
                    // 2) Prepare SMTP client from environment settings (no DI changes)
                    var host = Environment.GetEnvironmentVariable("SMTP_HOST") ?? "smtp.gmail.com";
                    var port = int.TryParse(Environment.GetEnvironmentVariable("SMTP_PORT"), out var p) ? p : 587;
                    var senderEmailCfg = "edshiptechnologies2000@gmail.com"; // <- your SenderEmail with domain
                    var senderNameCfg = "EdShip";
                    var fromEmail = Environment.GetEnvironmentVariable("SMTP_FROM") ?? senderEmailCfg;
                    var userEmail = Environment.GetEnvironmentVariable("SMTP_USER") ?? senderEmailCfg;
                    var pass = (Environment.GetEnvironmentVariable("SMTP_PASS") ?? "ikmm otye xmsf qunp").Replace(" ", "");
                    var useSsl = (Environment.GetEnvironmentVariable("SMTP_SSL") ?? "true")
                        .Equals("true", StringComparison.OrdinalIgnoreCase);
                    if (string.IsNullOrWhiteSpace(host))
                    {
                        _logger.LogWarning("Email send skipped: SMTP_HOST not configured.");
                    }
                    else
                    {
                        using var smtp = new System.Net.Mail.SmtpClient(host, port)
                        {
                            EnableSsl = useSsl,
                            DeliveryMethod = System.Net.Mail.SmtpDeliveryMethod.Network,
                            UseDefaultCredentials = false,
                            Credentials = new System.Net.NetworkCredential(userEmail, pass)
                        };
                        if (!string.IsNullOrWhiteSpace(userEmail) && !string.IsNullOrWhiteSpace(pass))
                        {
                            smtp.Credentials = new System.Net.NetworkCredential(userEmail, pass);
                        }
                        // 3) Send one email per transitioned pay register
                        foreach (var pr in transitioned)
                        {
                            if (!usersById.TryGetValue(pr.UserId, out var u) || string.IsNullOrWhiteSpace(u.Email))
                            {
                                _logger.LogInformation("Email not sent: no email for user {UserId} (PayRegisterId={Id})", pr.UserId, pr.Id);
                                continue;
                            }

                            try
                            {
                                // ----- 1. Build the payslip PDF on-the-fly (same logic you already have) -----
                                var vm = await BuildPayslipModelAsync(pr.UserId, pr.SchoolId, pr.Year, pr.Month, ct: default);
                                if (vm == null)
                                {
                                    _logger.LogWarning("Could not build payslip model for PayRegisterId={Id}", pr.Id);
                                    continue;
                                }
                                var pdfBytes = await GeneratePayslipPdfAsync(vm, ct: default);

                                // ----- 2. Prepare the mail -----
                                var to = u.Email!;
                                var subject = $"Payslip – {new DateTime(pr.Year, pr.Month, 1):MMMM yyyy}";
                                var body = $@"Hi {pr.FirstName} {pr.LastName},

Your payslip for {new DateTime(pr.Year, pr.Month, 1):MMMM yyyy} is attached.

Employee ID: {pr.EmployeeId}
Net Pay    : ₹ {pr.NetPay:0.00}

— Payroll Team";

                                var fromAddr = new System.Net.Mail.MailAddress(fromEmail, senderNameCfg);
                                using var mail = new System.Net.Mail.MailMessage(fromAddr, new System.Net.Mail.MailAddress(to))
                                {
                                    Subject = subject,
                                    Body = body,
                                    IsBodyHtml = false
                                };

                                // ----- 3. Attach the PDF -----
                                var attachment = new System.Net.Mail.Attachment(new MemoryStream(pdfBytes),
                                    $"Payslip_{pr.EmployeeId}_{pr.Year}{pr.Month:D2}.pdf",
                                    "application/pdf");
                                mail.Attachments.Add(attachment);

                                // ----- 4. Send -----
                                await smtp.SendMailAsync(mail);
                                _logger.LogInformation("Payslip PDF emailed to {Email} (PayRegisterId={Id})", to, pr.Id);
                            }
                            catch (Exception exSend)
                            {
                                _logger.LogWarning(exSend, "Failed sending payslip PDF for PayRegisterId={Id}", pr.Id);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Email dispatch section failed during GeneratePayslipByIdsAsync.");
                }
            }
            return (updated, skipped);
        }
        public async Task<Result<byte[]>> ExportSchoolPayrollCsvAsync(
        int schoolId, int year, int month, CancellationToken ct = default)
        => await ExportSchoolPayrollCsvAsyncInternal(schoolId, year, month, selectedUserIds: null, ct);

        // New overload for selected users (kept off the interface if you can’t change it yet)
        public async Task<Result<byte[]>> ExportSchoolPayrollCsvForUsersAsync(
            int schoolId, int year, int month, IEnumerable<Guid> selectedUserIds, CancellationToken ct = default)
            => await ExportSchoolPayrollCsvAsyncInternal(schoolId, year, month, selectedUserIds, ct);

        // Private helper that does the real work
        private async Task<Result<byte[]>> ExportSchoolPayrollCsvAsyncInternal(
            int schoolId,
            int year,
            int month,
            IEnumerable<Guid>? selectedUserIds,
            CancellationToken ct)
        {
            _logger.LogInformation(
                "ExportSchoolPayrollCsv: school={SchoolId}, {Month}/{Year}, selection={Selection}",
                schoolId, month, year,
                (selectedUserIds != null && selectedUserIds.Any())
                    ? string.Join(",", selectedUserIds)
                    : "ALL_ACTIVE");

            try
            {
                // 0) Fetch Active users from SMS and build a set of Active userIds (GUID-typed)
                var usersRes = await _userClient.GetAsync<Result<List<UserResponse>>>(
                    $"{ApiConstants.GetAllUsers}/{schoolId}?statusFilter=0" /*, ct  <-- pass ct if your client supports it */);

                var activeIds = (usersRes?.Data ?? new List<UserResponse>())
                    .Where(u => u.Id.HasValue && u.Status == UserStatus.Active)
                    .Select(u => u.Id!.Value) // Guid
                    .Distinct()
                    .ToHashSet();             // HashSet<Guid>

                if (activeIds.Count == 0)
                {
                    return new Result<byte[]>
                    {
                        Success = false,
                        Data = Array.Empty<byte>(),
                        Message = "No active users found for this school.",
                        StatusCode = "404"
                    };
                }

                // 0.1) If a selection was provided, narrow to intersection with active users
                HashSet<Guid> targetIds = activeIds;
                if (selectedUserIds != null && selectedUserIds.Any())
                {
                    targetIds = new HashSet<Guid>(activeIds);
                    targetIds.IntersectWith(selectedUserIds); // in-place intersection (avoids the LINQ Intersect confusion)

                    if (targetIds.Count == 0)
                    {
                        return new Result<byte[]>
                        {
                            Success = false,
                            Data = Array.Empty<byte>(),
                            Message = "None of the selected users are active or belong to this school.",
                            StatusCode = "404"
                        };
                    }
                }

                // 1) Query pay registers ONLY for target GUID user IDs
                var regs = await _db.PayRegisters
                    .AsNoTracking()
                    .Include(r => r.Items)
                    .Where(r => r.SchoolId == schoolId
                                && r.Year == year
                                && r.Month == month
                                && targetIds.Contains(r.UserId))  // <-- r.UserId must be Guid
                    .OrderBy(r => r.FirstName).ThenBy(r => r.LastName).ThenBy(r => r.EmployeeId)
                    .ToListAsync(ct);

                if (regs.Count == 0)
                {
                    return new Result<byte[]>
                    {
                        Success = false,
                        Data = Array.Empty<byte>(),
                        Message = (selectedUserIds != null && selectedUserIds.Any())
                            ? "No pay register rows found for the selected active users in this period."
                            : "No pay register rows found for active users in this period.",
                        StatusCode = "404"
                    };
                }

                // 2) Build dynamic component columns
                var compKeys = regs
                    .SelectMany(r => r.Items ?? new List<PayRegisterItem>())
                    .Select(i => new { i.ComponentId, Name = i.ComponentName ?? $"Comp-{i.ComponentId}" })
                    .Distinct()
                    .OrderBy(x => x.ComponentId)
                    .ToList();

                // 3) CSV helpers
                static string Q(string? s)
                {
                    s ??= string.Empty;
                    var needQuote = s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r');
                    if (s.Contains('"')) s = s.Replace("\"", "\"\"");
                    return needQuote ? $"\"{s}\"" : s;
                }
                static string ExcelText(string? s)
                {
                    if (string.IsNullOrEmpty(s)) return string.Empty;
                    var t = s.Replace("\"", "\"\"");
                    return $"=\"{t}\"";
                }

                var sb = new System.Text.StringBuilder();

                // 4) Header row
                var header = new List<string>
            {
                "PayRegisterId","SchoolId","Year","Month",
                "EmployeeId","FirstName","MiddleName","LastName",
                "DateOfJoining","Gender","Department","Designation",
                "NoOfDaysInMonth","NoOfWorkingDays","WFO","LOP",
                "NetSalary","AdhocEarnings","AdhocDeductions","NetPay",
                "PayrollStatus","PayoutStatus",
                "PanNumber","BankAccountHolderName","BankAccountNumber","BankName","BranchName","IFSC","ESINo","PFNo",
            };
                header.AddRange(compKeys.Select(k => $"CMP:{k.ComponentId}:{k.Name}"));
                sb.AppendLine(string.Join(",", header.Select(Q)));

                // 5) Rows
                foreach (var r in regs)
                {
                    var amounts = (r.Items ?? new List<PayRegisterItem>())
                        .GroupBy(i => i.ComponentId)
                        .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

                    var row = new List<string>
                {
                    r.Id.ToString(),
                    r.SchoolId.ToString(),
                    r.Year.ToString(),
                    r.Month.ToString(),
                    r.EmployeeId ?? string.Empty,
                    r.FirstName ?? string.Empty,
                    r.MiddleName ?? string.Empty,
                    r.LastName ?? string.Empty,
                    r.DateOfJoining.ToString(),
                    r.Gender ?? string.Empty,
                    r.Department ?? string.Empty,
                    r.Designation ?? string.Empty,
                    r.NoOfDaysInMonth.ToString(),
                    r.NoOfWorkingDays.ToString(),
                    r.WfoCount.ToString(),
                    r.LopDays.ToString("0.##"),
                    r.NetSalary.ToString("0.00"),
                    r.AdhocEarnings.ToString("0.00"),
                    r.AdhocDeductions.ToString("0.00"),
                    r.NetPay.ToString("0.00"),
                    r.PayrollStatus ?? "Pending",
                    r.PayoutStatus.ToString(),
                    r.PanNumber ?? string.Empty,
                    r.BankAccountHolderName ?? string.Empty,
                    ExcelText(r.BankAccountNumber),
                    r.BankName ?? string.Empty,
                    r.BranchName ?? string.Empty,
                    ExcelText(r.IfscCode),
                    ExcelText(r.ESINo),
                    ExcelText(r.PFNo)
                };

                    foreach (var key in compKeys)
                        row.Add(amounts.TryGetValue(key.ComponentId, out var amt) ? amt.ToString("0.00") : "0.00");

                    sb.AppendLine(string.Join(",", row.Select(Q)));
                }

                var utf8bom = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
                var bytes = utf8bom.GetBytes(sb.ToString());
                return new Result<byte[]>
                {
                    Success = true,
                    Data = bytes,
                    Message = (selectedUserIds != null && selectedUserIds.Any())
                        ? "Payroll CSV generated for selected active users."
                        : "Payroll CSV generated (Active users only).",
                    StatusCode = "200"
                };
            }
            catch (OperationCanceledException)
            {
                return new Result<byte[]>
                {
                    Success = false,
                    Data = Array.Empty<byte>(),
                    Message = "Request cancelled.",
                    StatusCode = "499"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ExportSchoolPayrollCsv failed for school {SchoolId}, {Year}-{Month}", schoolId, year, month);
                return new Result<byte[]>
                {
                    Success = false,
                    Data = Array.Empty<byte>(),
                    Message = "Failed to generate payroll export.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }
    }
}