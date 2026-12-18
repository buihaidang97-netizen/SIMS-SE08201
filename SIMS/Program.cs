using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.Patterns.EnrollmentRules;
using SIMS.Patterns.Factory;
using SIMS.Patterns.Observer;
using SIMS.Patterns.Strategy;
using SIMS.SimsDB;
using SIMS.SimsDB.Seed;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("LocalPreview:EphemeralKeys"))
{
    builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
}

builder.Services.AddDbContext<SimsDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IDashboardRepository, DashboardRepository>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<IUserService>(sp => sp.GetRequiredService<UserService>());
builder.Services.AddScoped<IAuthUserService>(sp => sp.GetRequiredService<UserService>());
builder.Services.AddScoped<IProfileService>(sp => sp.GetRequiredService<UserService>());
builder.Services.AddScoped<IAuthCookieService, AuthCookieService>();

builder.Services.Configure<FirebaseOptions>(builder.Configuration.GetSection("Firebase"));
builder.Services.AddHttpClient();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IFirebaseTokenVerifier, FirebaseTokenVerifier>();

builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddScoped<IEmailSender, EmailSender>();
builder.Services.AddScoped<IOtpService, OtpService>();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(15);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
// HIẾU – Chuyên ngành
builder.Services.AddScoped<IMajorRepository, MajorRepository>();
builder.Services.AddScoped<IMajorService, MajorService>();
builder.Services.AddScoped<IAttendanceRepository, AttendanceRepository>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddScoped<IStudentNotificationRepository, StudentNotificationRepository>();
builder.Services.AddScoped<IStudentNotificationService, StudentNotificationService>();
builder.Services.AddScoped<IStudentLearningRepository, StudentLearningRepository>();
builder.Services.AddScoped<IStudentLearningService, StudentLearningService>();
builder.Services.AddScoped<IAnnouncementRepository, AnnouncementRepository>();
builder.Services.AddScoped<IAnnouncementService, AnnouncementService>();
builder.Services.AddScoped<IAssignmentNotificationSink, SqlAssignmentNotificationSink>();
builder.Services.AddScoped<IAssignmentObserver, StudentNotifier>();
builder.Services.AddScoped<IAssignmentObserver, DeadlineReminderObserver>();
builder.Services.AddScoped<AssignmentPublisher>();
builder.Services.AddScoped<IAssignmentNotificationRepository, AssignmentNotificationRepository>();
builder.Services.AddScoped<IAssignmentNotificationService, AssignmentNotificationService>();
builder.Services.AddScoped<IDeadlineReminderRepository, DeadlineReminderRepository>();
builder.Services.AddScoped<IDeadlineReminderService, DeadlineReminderService>();
// HIẾU – Môn học
builder.Services.AddScoped<ISubjectRepository, SubjectRepository>();
builder.Services.AddScoped<ISubjectService, SubjectService>();
// HIẾU – Lớp học
builder.Services.AddScoped<IClassRepository, ClassRepository>();
builder.Services.AddScoped<IClassLookupRepository, ClassLookupRepository>();
builder.Services.AddScoped<IClassService, ClassService>();
builder.Services.AddScoped<IRescheduleNotifier, RescheduleNotifier>();
builder.Services.AddScoped<IClassSessionService, ClassSessionService>();
// HIẾU – Ghi danh: các quy tắc chạy theo đúng thứ tự đăng ký bên dưới.
builder.Services.AddSingleton<IEnrollmentRule, ActiveStudentRule>();
builder.Services.AddSingleton<IEnrollmentRule, MajorMatchRule>();
builder.Services.AddSingleton<IEnrollmentRule, NotEnrolledRule>();
builder.Services.AddSingleton<IEnrollmentRule, CapacityRule>();
builder.Services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
builder.Services.AddScoped<IEnrollmentService, EnrollmentService>();
// HIẾU – Lớp phụ trách (Giảng viên); điểm danh từng buổi ở trang /Attendance của Ngọc.
builder.Services.AddScoped<ITeacherClassRepository, TeacherClassRepository>();
builder.Services.AddScoped<ITeacherClassService, TeacherClassService>();
// HIẾU – Nhật ký sửa điểm danh (AttendanceService ghi khi sửa phiếu đã lưu; Admin xem).
builder.Services.AddScoped<IAttendanceEditRepository, AttendanceEditRepository>();
builder.Services.AddScoped<IAttendanceEditLogService, AttendanceEditLogService>();
// THẮNG – Bài tập / Chấm điểm / Báo cáo / Học liệu
// ===== [DEPENDENCY INJECTION của module Bài tập] - thầy hỏi "đăng ký DI ở đâu" thì chỉ khối này =====
// Singleton = 1 đối tượng dùng chung cả ứng dụng (dùng cho class KHÔNG giữ trạng thái theo request).
// Scoped    = mỗi HTTP request 1 đối tượng (bắt buộc cho Repository/Service vì dùng SimsDbContext - cũng là Scoped).
// Đồng hồ giờ Việt Nam để so hạn nộp.
builder.Services.AddSingleton<AssignmentClock>();
// Lưu file vào App_Data/uploads.
builder.Services.AddSingleton<IFileStorage, LocalFileStorage>();
// STRATEGY PATTERN: đăng ký 2 chiến lược chấm cho CÙNG interface -> GradingService nhận IEnumerable<IAssignmentGrader> gồm cả 2.
builder.Services.AddSingleton<IAssignmentGrader, EssayGrader>();
builder.Services.AddSingleton<IAssignmentGrader, QuizGrader>();
// FACTORY PATTERN: factory tạo bộ xuất CSV/PDF.
builder.Services.AddSingleton<IReportExporterFactory, ReportExporterFactory>();
// Ghép ảnh trang đã vẽ chấm thành PDF.
builder.Services.AddSingleton<IAnnotatedPdfBuilder, AnnotatedPdfBuilder>();
// REPOSITORY (truy cập DB).
builder.Services.AddScoped<IAssignmentRepository, AssignmentRepository>();
builder.Services.AddScoped<ISubmissionRepository, SubmissionRepository>();
builder.Services.AddScoped<IMaterialRepository, MaterialRepository>();
builder.Services.AddScoped<IReportRepository, ReportRepository>();
// SERVICE (nghiệp vụ).
builder.Services.AddScoped<IGradingService, GradingService>();
builder.Services.AddScoped<IAssignmentService, AssignmentService>();
builder.Services.AddScoped<ISubmissionService, SubmissionService>();
builder.Services.AddScoped<IMaterialService, MaterialService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddHostedService<DeadlineReminderWorker>();
builder.Services.AddHostedService<RejectedUserCleanupService>();
builder.Services.AddOptions<DeadlineReminderOptions>()
    .Bind(builder.Configuration.GetSection("Notifications:DeadlineReminders"))
    .Validate(options => options.PollInterval >= TimeSpan.FromSeconds(5) && options.PollInterval <= TimeSpan.FromMinutes(5),
        "PollInterval phải từ 5 giây đến 5 phút.")
    .Validate(options => options.MaxDeliveriesPerCycle is >= 1 and <= 500, "MaxDeliveriesPerCycle phải từ 1 đến 500.")
    .ValidateOnStart();
builder.Services.AddOptions<AssignmentNotificationOptions>()
    .Bind(builder.Configuration.GetSection("Notifications:AssignmentCreated"))
    .Validate(options => options.DeadlineUtcOffset >= TimeSpan.FromHours(-14)
        && options.DeadlineUtcOffset <= TimeSpan.FromHours(14)
        && options.DeadlineUtcOffset.Ticks % TimeSpan.TicksPerMinute == 0, "DeadlineUtcOffset phải là số phút trong khoảng UTC-14 đến UTC+14.")
    .ValidateOnStart();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login";
        options.AccessDeniedPath = "/Login/Denied";
        options.Events = new CookieAuthenticationEvents
        {
            // Đồng bộ lại trạng thái/vai trò từ DB để lệnh khóa, từ chối hoặc đổi role có hiệu lực ngay.
            OnValidatePrincipal = async context =>
            {
                var idText = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(idText, out var userId)) return;

                var profiles = context.HttpContext.RequestServices.GetRequiredService<IProfileService>();
                var user = await profiles.GetByIdAsync(userId);
                if (user == null)
                {
                    context.RejectPrincipal();
                    var cookie = context.HttpContext.RequestServices.GetRequiredService<IAuthCookieService>();
                    await cookie.SignOutAsync();
                    return;
                }

                var currentRole = context.Principal!.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                var currentStatus = context.Principal!.FindFirst("account_status")?.Value ?? SIMS.SimsDB.Entities.UserStatuses.Active;
                if (currentRole != user.Role || currentStatus != user.Status)
                {
                    var keepOnboarding = context.Principal!.HasClaim("profile_incomplete", "true");
                    var cookie = context.HttpContext.RequestServices.GetRequiredService<IAuthCookieService>();
                    await cookie.SignInAsync(user, keepOnboarding, user.Status);
                    context.ShouldRenew = true;
                }
            }
        };
    });

builder.Services.AddControllersWithViews();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    // Tao/cap nhat schema bang EF Migrations roi moi nap du lieu mau.
    var db = scope.ServiceProvider.GetRequiredService<SimsDbContext>();
    db.Database.Migrate();
    DbSeeder.Seed(db);

    // Dữ liệu demo bổ sung của từng thành viên (Seed/Members/*Seeder.cs), chỉ ở máy dev.
    if (app.Environment.IsDevelopment())
        SeederRunner.RunAll(db, app.Logger);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// Buộc tài khoản Google mới hoàn thiện hồ sơ và chặn tài khoản chưa Active ngoài cửa sổ chờ.
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        var path = context.Request.Path.Value ?? "";
        var isLogout = path.StartsWith("/Login/Logout", StringComparison.OrdinalIgnoreCase);

        if (context.User.HasClaim("profile_incomplete", "true"))
        {
            var allowed = isLogout
                       || path.Equals("/Profile", StringComparison.OrdinalIgnoreCase)
                       || path.Equals("/Profile/Index", StringComparison.OrdinalIgnoreCase);
            if (!allowed)
            {
                context.Response.Redirect("/Profile");
                return;
            }
        }
        else if (context.User.HasClaim(c => c.Type == "account_status" && c.Value != SIMS.SimsDB.Entities.UserStatuses.Active))
        {
            var allowed = isLogout
                       || path.Equals("/Login/AccountStatus", StringComparison.OrdinalIgnoreCase);
            if (!allowed)
            {
                context.Response.Redirect("/Login/AccountStatus");
                return;
            }
        }
    }
    await next();
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=Index}/{id?}");

app.Run();
