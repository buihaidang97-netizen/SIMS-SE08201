using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.Patterns.Observer;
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
builder.Services.AddScoped<IUserRepository, UserRepository>();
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
builder.Services.AddHostedService<DeadlineReminderWorker>();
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

// Buộc tài khoản Google mới hoàn thiện hồ sơ trước khi truy cập các chức năng khác.
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true
        && context.User.HasClaim("profile_incomplete", "true"))
    {
        var path = context.Request.Path.Value ?? "";
        var allowed = path.Equals("/Profile", StringComparison.OrdinalIgnoreCase)
                   || path.Equals("/Profile/Index", StringComparison.OrdinalIgnoreCase)
                   || path.StartsWith("/Login/Logout", StringComparison.OrdinalIgnoreCase);
        if (!allowed)
        {
            context.Response.Redirect("/Profile");
            return;
        }
    }
    await next();
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=Index}/{id?}");

app.Run();
