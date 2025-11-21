using HRMS.Entity.Models;
using HRMS.Entity.Repositories;
using HRMS.Services.BackgroundServices;
using HRMS.Services.Common.Helpers;
using HRMS.Services.EmailService;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using HRMS.Services.Repositories;
using Microsoft.EntityFrameworkCore;
using Serilog;
using SMSystem.Services.Interfaces;
using SMSystem.Services.Repository;
using System;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

var logger = new LoggerConfiguration().ReadFrom.
    Configuration(builder.Configuration).Enrich.FromLogContext().CreateLogger();
builder.Logging.ClearProviders();
builder.Logging.AddSerilog(logger);

// Add services to the container.
builder.Services.AddControllers()
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Add Memory Cache for performance optimization
builder.Services.AddMemoryCache();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add CORS policy
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        policy => policy.AllowAnyOrigin()
                        .AllowAnyMethod()
                        .AllowAnyHeader());
});

// SMS API configuration
builder.Services.Configure<StudentManagementApiSettings>(
    builder.Configuration.GetSection("ApiConfiguration"));

//builder.Services.Configure<BackfillOptions>(o =>
//{
//    o.TimeZoneId = "Asia/Kolkata"; // 12:00 AM IST
//    o.CreateRowsOnHoliday = false;
//    o.CreateRowsOnWeeklyOff = false;
//});

//builder.Services.AddHostedService<DailyAttendanceBackfillService>();
builder.Services.AddHttpClient<ISmsApiClient, SmsApiClient>(client =>
{
    var baseUrl = builder.Configuration["ApiConfiguration:ClientUrl"]; 
    if (!string.IsNullOrWhiteSpace(baseUrl))
        client.BaseAddress = new Uri(baseUrl); // MUST be absolute and end with /
});



builder.Services.AddHostedService<DailyAbsenceScheduler>();

// Add HttpClient and GenericUserClientRepository
builder.Services.AddHttpClient();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IGenericUserClientRepository, VisionPlus.Services.Services.GenericHttpClients.GenericUserClientRepository>();

// Service Injections
builder.Services.AddScoped<IAdhocService, AdhocService>();
builder.Services.AddScoped<IAdhocEarningService, AdhocEarningService>();
builder.Services.AddScoped<IAdhocDeductionService, AdhocDeductionService>();
builder.Services.AddScoped<ISalaryComponentService, SalaryComponentService>();
builder.Services.AddScoped<ISalaryStructureService, SalaryStructureService>();
builder.Services.AddScoped<IAssignSalaryStructureService, AssignSalaryStructureService>();
builder.Services.AddScoped<IReimbursementService, ReimbursementService>();
// builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IEmailSender, EmailSender>();
builder.Services.AddScoped<IAttendanceRuleRepository, AttendanceRuleRepository>();
builder.Services.AddScoped<IPunchService, PunchService>();
builder.Services.AddScoped<IPayrollAttendanceService, PayrollAttendanceService>();
builder.Services.AddScoped<ISalaryRevisionService, SalaryRevisionService>();
builder.Services.AddScoped<ISalaryOnHoldService, SalaryOnHoldService>();
builder.Services.AddScoped<IPayRegisterService, PayRegisterService>();

// Additional services
//builder.Services.AddScoped<IDepartmentService, DepartmentService>();
builder.Services.AddScoped<ILeaveService, LeaveService>();
builder.Services.AddScoped<IResignationService, ResignationService>();
builder.Services.AddScoped<ICompanyRuleInterface, CompanyRuleRepository>(); 
builder.Services.AddScoped<ICompanyPolicyService, CompanyPolicyService>();
builder.Services.AddScoped<ICompanyProfileService, CompanyProfileService>();
//builder.Services.AddScoped<IDesignationService, DesignationService>();
builder.Services.AddScoped<IBankAccountService, BankAccountService>();
builder.Services.AddScoped<ICompOffService, CompOffService>();
builder.Services.AddScoped<IEducationalQualificationRepository, EducationalQualificationRepository>();
builder.Services.AddScoped<IFamilyMemberRepository, FamilyMemberRepository>();
builder.Services.AddScoped<IEmergencyContactRepository, EmergencyContactRepository>();
builder.Services.AddScoped<IIdProofRepository, IdProofRepository>();
builder.Services.AddScoped<ICertificationRepository, CertificationRepository>();
builder.Services.AddScoped<IAssignRuleRepository, AssignRuleRepository>();
builder.Services.AddScoped<IPunchLogService, PunchLogServices>();
builder.Services.AddScoped<IPenaltyLogRepository, PenaltyLogRepository>();
builder.Services.AddScoped<IWorkDetailRepository, WorkDetailRepository>();
builder.Services.AddScoped<IExperienceCertificateRepository, ExperienceCertificateRepository>();
builder.Services.AddScoped<ICertificateDownloadLogRepository, CertificateDownloadLogRepository>();
builder.Services.AddScoped<IWorkWeekRepository, WorkWeekRepository>();
builder.Services.AddScoped<IAssignWorkWeekRepository, AssignWorkWeekRepository>();
builder.Services.AddScoped<IExperienceCertificateService, ExperienceCertificateService>();
builder.Services.AddScoped<IGeoFenceService, GeoFenceService>();
builder.Services.AddScoped<IExportService, ExportService>();
builder.Services.AddScoped<IUserVerificationRepository, UserVerificationRepository>();
builder.Services.AddScoped<IEmailService, EmailService>();
//builder.Services.AddScoped<ISmsApiClient, SmsApiClient>();
builder.Services.AddScoped<SendMissingInfoNotification>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddHostedService<AutoApproveTodayLeavesService>();


// Background Services (commented out until EmailSender is fixed)
builder.Services.AddHostedService<ResignationBackgroundService>();
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Enable Swagger in all environments
app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();
app.UseStaticFiles();

// Enable CORS
app.UseCors("AllowAll");

// Fix middleware order: Authentication before Authorization
app.UseAuthentication();
app.UseAuthorization();

app.UseRouting();
app.MapControllers();

app.Run();
