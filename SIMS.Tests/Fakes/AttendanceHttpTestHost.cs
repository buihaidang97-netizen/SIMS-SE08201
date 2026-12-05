using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SIMS.Controllers.Teacher;
using SIMS.Interfaces;
using SIMS.Services;

namespace SIMS.Tests.Fakes;

internal sealed class AttendanceHttpTestHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private AttendanceHttpTestHost(WebApplication app, HttpClient client, FakeAttendanceRepository repository)
    {
        _app = app;
        Client = client;
        Repository = repository;
    }

    public HttpClient Client { get; }
    public FakeAttendanceRepository Repository { get; }

    public static async Task<AttendanceHttpTestHost> StartAsync(Func<IAttendanceService, IAttendanceService>? decorateService = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(AttendanceController).Assembly.GetName().Name,
            ContentRootPath = FindContentRoot(),
            EnvironmentName = "Development"
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAuthentication("AttendanceTest")
            .AddScheme<AuthenticationSchemeOptions, AttendanceTestAuthenticationHandler>("AttendanceTest", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(AttendanceController).Assembly);
        var repository = new FakeAttendanceRepository();
        builder.Services.AddSingleton<IAttendanceRepository>(repository);
        builder.Services.AddScoped<IAttendanceService>(_ =>
        {
            IAttendanceService service = new AttendanceService(repository);
            return decorateService?.Invoke(service) ?? service;
        });
        var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllerRoute("default", "{controller=Login}/{action=Index}/{id?}");
        await app.StartAsync();

        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(app.Urls.Single()),
            Timeout = TimeSpan.FromSeconds(15)
        };
        return new AttendanceHttpTestHost(app, client, repository);
    }

    private static string FindContentRoot()
    {
        var configured = Environment.GetEnvironmentVariable("SIMS_TEST_CONTENT_ROOT");
        if (!string.IsNullOrEmpty(configured) && File.Exists(Path.Combine(configured, "SIMS.csproj"))) return configured;
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var folder = new DirectoryInfo(start); folder != null; folder = folder.Parent)
            {
                var candidate = Path.Combine(folder.FullName, "SIMS");
                if (File.Exists(Path.Combine(candidate, "SIMS.csproj"))) return candidate;
            }
        }
        throw new DirectoryNotFoundException("Cannot locate SIMS views. Set SIMS_TEST_CONTENT_ROOT for an isolated test project.");
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
