using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SIMS.Controllers.Student;
using SIMS.Interfaces;
using SIMS.Patterns.Observer;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.Tests.Helpers;

namespace SIMS.Tests.Fakes;

internal sealed class NotificationsHttpTestHost : IAsyncDisposable
{
    private readonly WebApplication _app;
    private NotificationsHttpTestHost(WebApplication app) => _app = app;
    public Uri BaseAddress => new(_app.Urls.Single());
    public HttpClient CreateClient() => new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        BaseAddress = BaseAddress,
        Timeout = TimeSpan.FromSeconds(20)
    };

    public static async Task<NotificationsHttpTestHost> StartAsync(AttendanceSqlServerFixture fixture, TimeProvider? clock = null,
        Action<IServiceCollection>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(NotificationsController).Assembly.GetName().Name,
            ContentRootPath = FindContentRoot(),
            EnvironmentName = "Development"
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.LoginPath = "/Login";
            options.AccessDeniedPath = "/Login/Denied";
        });
        builder.Services.AddAuthorization();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(NotificationsController).Assembly);
        builder.Services.AddScoped(_ => fixture.CreateContext());
        builder.Services.AddSingleton<TimeProvider>(clock ?? TimeProvider.System);
        builder.Services.AddScoped<IUserRepository, UserRepository>();
        builder.Services.AddPasswordLoginForTests();
        builder.Services.AddScoped<IStudentNotificationRepository, StudentNotificationRepository>();
        builder.Services.AddScoped<IStudentNotificationService, StudentNotificationService>();
        builder.Services.AddScoped<IAssignmentNotificationSink, SqlAssignmentNotificationSink>();
        builder.Services.AddScoped<IStudentLearningRepository, StudentLearningRepository>();
        builder.Services.AddScoped<IStudentLearningService, StudentLearningService>();
        builder.Services.AddScoped<IAnnouncementRepository, AnnouncementRepository>();
        builder.Services.AddScoped<IAnnouncementService, AnnouncementService>();
        builder.Services.AddScoped<IAttendanceRepository, AttendanceRepository>();
        builder.Services.AddScoped<IAttendanceService, AttendanceService>();
        // DashboardController (PR #14) cần IDashboardService; các test mở /Dashboard để lấy antiforgery token.
        builder.Services.AddScoped<IDashboardRepository, DashboardRepository>();
        builder.Services.AddScoped<IDashboardService, DashboardService>();
        configure?.Invoke(builder.Services);
        var app = builder.Build();
        app.UseStaticFiles();
        app.UseRouting();
        app.UseSession();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllerRoute("default", "{controller=Login}/{action=Index}/{id?}");
        await app.StartAsync();
        return new(app);
    }

    private static string FindContentRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "SIMS");
            if (File.Exists(Path.Combine(candidate, "SIMS.csproj"))) return candidate;
        }
        throw new DirectoryNotFoundException("SIMS content root was not found.");
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
