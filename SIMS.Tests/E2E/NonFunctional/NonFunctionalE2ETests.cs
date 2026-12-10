using System.Diagnostics;
using System.Text.Json;
using Microsoft.Playwright;
using SIMS.Tests.Helpers.Hieu;
using Xunit.Abstractions;
using static Microsoft.Playwright.Assertions;

namespace SIMS.Tests.E2E.NonFunctional;

/// <summary>
/// Kiểm thử phi chức năng trên trình duyệt thật (Table 7 ở ASM 1): thời gian phản hồi dưới 3 giây,
/// giao diện vừa màn hình điện thoại, đăng nhập bằng bàn phím và các mục tiếp cận cơ bản của WCAG 2.1.
/// </summary>
[Collection(HieuE2ECollection.Name)]
[Trait("Category", "E2E")]
public sealed class NonFunctionalE2ETests
{
    private static readonly string[] AdminPages = ["/Dashboard", "/Users", "/Major", "/Subject", "/Class", "/Report"];
    private readonly HieuE2EFixture _fixture;
    private readonly ITestOutputHelper _output;

    public NonFunctionalE2ETests(HieuE2EFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    private static async Task<IPage> LoginAsAdminAsync(IPage page)
    {
        await page.GotoAsync("/Login");
        await page.FillAsync("#Login_Email", HieuAdminClient.AdminEmail);
        await page.FillAsync("#Login_Password", HieuAdminClient.SeedPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();
        await Expect(page.Locator("a.nav-link[href='/Users']")).ToBeVisibleAsync();
        return page;
    }

    [Fact]
    public async Task Performance_MainAdminPages_LoadInUnderThreeSeconds()
    {
        var page = await LoginAsAdminAsync(await _fixture.NewPageAsync());

        foreach (var url in AdminPages)
        {
            var watch = Stopwatch.StartNew();
            var response = await page.GotoAsync(url, new() { WaitUntil = WaitUntilState.Load });
            watch.Stop();
            _output.WriteLine($"{url}: {watch.ElapsedMilliseconds} ms");

            Assert.True(response!.Ok, $"{url} trả về HTTP {response.Status}");
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"{url} mất {watch.ElapsedMilliseconds} ms");
        }

        await page.Context.CloseAsync();
    }

    [Fact]
    public async Task Usability_MainAdminPages_FitMobileScreenWithoutHorizontalScroll()
    {
        var page = await LoginAsAdminAsync(await _fixture.NewPageAsync());
        await page.SetViewportSizeAsync(375, 812);

        foreach (var url in AdminPages)
        {
            await page.GotoAsync(url);
            var size = await page.EvaluateAsync<int[]>("() => [document.documentElement.scrollWidth, window.innerWidth]");
            var (scrollWidth, viewport) = (size[0], size[1]);
            _output.WriteLine($"{url}: scrollWidth {scrollWidth}, viewport {viewport}");
            Assert.True(scrollWidth <= viewport, $"{url} rộng {scrollWidth}px, vượt màn hình {viewport}px");
        }

        await page.Context.CloseAsync();
    }

    [Fact]
    public async Task Accessibility_KeyboardOnlySignIn_AndPagesHaveLanguageTitleAndImageText()
    {
        // WCAG 2.1.1 Keyboard: đăng nhập được chỉ bằng bàn phím (Tab chuyển ô, Enter gửi form).
        var page = await _fixture.NewPageAsync();
        await page.GotoAsync("/Login");
        await page.FocusAsync("#Login_Email");
        await page.Keyboard.TypeAsync(HieuAdminClient.AdminEmail);
        await page.Keyboard.PressAsync("Tab");
        Assert.Equal("Login_Password", await page.EvaluateAsync<string>("() => document.activeElement.id"));
        await page.Keyboard.TypeAsync(HieuAdminClient.SeedPassword);
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("a.nav-link[href='/Users']")).ToBeVisibleAsync();

        // WCAG 3.1.1 Language, 2.4.2 Page Titled, 1.1.1 Non-text Content.
        var problems = new List<string>();
        foreach (var url in AdminPages)
        {
            await page.GotoAsync(url);
            var json = await page.EvaluateAsync<JsonElement>(@"() => ({
                lang: document.documentElement.lang,
                title: document.title,
                noAlt: [...document.querySelectorAll('img')].filter(i => !i.hasAttribute('alt')).map(i => i.src)
            })");
            var lang = json.GetProperty("lang").GetString();
            var title = json.GetProperty("title").GetString();
            var noAlt = json.GetProperty("noAlt").EnumerateArray().Select(x => x.GetString()).ToList();
            _output.WriteLine($"{url}: lang={lang}, title={title}, noAlt=[{string.Join(", ", noAlt)}]");

            if (string.IsNullOrWhiteSpace(lang)) problems.Add($"{url} thiếu thuộc tính lang");
            if (string.IsNullOrWhiteSpace(title)) problems.Add($"{url} thiếu tiêu đề trang");
            if (noAlt.Count > 0) problems.Add($"{url} có ảnh thiếu alt: {string.Join(", ", noAlt)}");
        }

        Assert.True(problems.Count == 0, string.Join(" | ", problems));

        await page.Context.CloseAsync();
    }
}
