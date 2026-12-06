using Microsoft.AspNetCore.Builder;

namespace SIMS.AttendanceDemo.Tests;

internal sealed class DemoTestHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private DemoTestHost(WebApplication app, HttpClient client)
    {
        _app = app;
        Client = client;
    }

    public HttpClient Client { get; }

    public static async Task<DemoTestHost> StartAsync()
    {
        var app = DemoApplication.Create(new[] { "--environment", "Development", "--DemoPort", "0", "--Logging:LogLevel:Default", "Warning" });
        await app.StartAsync();
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(app.Urls.Single()),
            Timeout = TimeSpan.FromSeconds(15)
        };
        return new DemoTestHost(app, client);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
