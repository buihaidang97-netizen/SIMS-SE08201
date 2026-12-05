using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using SIMS.Controllers.Teacher;
using SIMS.Interfaces;
using SIMS.Services;

namespace SIMS.AttendanceDemo;

public static class DemoApplication
{
    public static WebApplication Create(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(DemoApplication).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory,
            WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
        });
        if (!builder.Environment.IsDevelopment())
            throw new InvalidOperationException("Demo chỉ chạy trong Development. Thêm --environment Development khi khởi động.");
        var port = builder.Configuration.GetValue("DemoPort", 5190);
        if (port is < 0 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port));

        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAuthentication("DemoTeacher")
            .AddScheme<AuthenticationSchemeOptions, DemoTeacherAuthenticationHandler>("DemoTeacher", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<DemoAttendanceStore>();
        builder.Services.AddScoped<IAttendanceRepository, DemoAttendanceRepository>();
        builder.Services.AddScoped<IAttendanceService, AttendanceService>();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(AttendanceController).Assembly);

        var app = builder.Build();
        app.UseStaticFiles();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllerRoute("default", "{controller=Attendance}/{action=Index}/{id?}");
        return app;
    }
}
