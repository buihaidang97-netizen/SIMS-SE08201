using Microsoft.Playwright;

namespace SIMS.Tests.Helpers.Hieu;

/// <summary>
/// App thật chạy trên Kestrel (cổng ngẫu nhiên) + DB SQL GUID riêng, trình duyệt Edge/Chrome có sẵn
/// điều khiển bằng Playwright (không cần tải browser). Đặt SIMS_E2E_HEADED=1 để xem trình duyệt.
/// </summary>
public sealed class HieuE2EFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;

    public HieuWebAppFactory Factory { get; } = new();
    public IBrowser Browser { get; private set; } = null!;
    public string BaseUrl { get; private set; } = "";

    public async Task InitializeAsync()
    {
        Factory.UseKestrel(0);
        Factory.StartServer();
        BaseUrl = Factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');

        _playwright = await Playwright.CreateAsync();
        var headless = Environment.GetEnvironmentVariable("SIMS_E2E_HEADED") != "1";
        Browser = await LaunchInstalledBrowserAsync(_playwright, headless);
    }

    /// <summary>Trang mới (cookie riêng) đã đăng nhập bằng tài khoản seed.</summary>
    public async Task<IPage> NewLoggedInPageAsync(string email = HieuAdminClient.AdminEmail)
    {
        var context = await Browser.NewContextAsync(new BrowserNewContextOptions { BaseURL = BaseUrl, Locale = "vi-VN" });
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(15_000);

        await page.GotoAsync("/Login");
        await page.FillAsync("#Login_Email", email);
        await page.FillAsync("#Login_Password", HieuAdminClient.SeedPassword);
        await page.ClickAsync("form:has(#Login_Email) button[type=submit]");
        await page.WaitForURLAsync("**/Dashboard**");
        return page;
    }

    public async Task DisposeAsync()
    {
        if (Browser != null) await Browser.CloseAsync();
        _playwright?.Dispose();
        await Factory.DisposeAsync();
    }

    private static async Task<IBrowser> LaunchInstalledBrowserAsync(IPlaywright playwright, bool headless)
    {
        Exception? last = null;
        foreach (var channel in new[] { "msedge", "chrome" })
        {
            try
            {
                return await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = channel, Headless = headless });
            }
            catch (PlaywrightException ex)
            {
                last = ex;
            }
        }
        throw new InvalidOperationException("Không mở được Edge hoặc Chrome cho test E2E.", last);
    }
}
