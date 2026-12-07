using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;
using static Microsoft.Playwright.Assertions;

namespace SIMS.Tests.Integration;

public sealed partial class PrototypeScreensIntegrationTests
{
    [Fact]
    [Trait("Category", "Browser")]
    public async Task PrototypeFiltersBrowser_SearchResetPagingAndResponsiveAcrossRoles()
    {
        var data = await SeedAsync();
        await SeedFilterInboxAsync(data);
        await using (var db = _fixture.CreateContext())
        {
            db.ClassSessions.Add(new ClassSession { ClassId = data.Data.Class.ClassId, Date = new(2026, 12, 6), Room = "LAB-FILTER" });
            db.Announcements.Add(SentMessage(data.AdminId, "Bảo trì Filter", "School", null));
            db.Announcements.Add(SentMessage(data.AdminId, "Lịch lớp Filter", "Class", data.Data.Class.ClassId));
            await db.SaveChangesAsync();
        }
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Channel = "chrome", Headless = true });
        await using var context = await browser.NewContextAsync(new()
        {
            BaseURL = host.BaseAddress.ToString(), Locale = "vi-VN", ViewportSize = new() { Width = 1440, Height = 1000 }, ReducedMotion = ReducedMotion.Reduce
        });
        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(15000);

        await BrowserLoginAsync(page, data.TeacherEmail);
        await page.GotoAsync("/Attendance");
        await Expect(page.Locator(".prototype-topbar .prototype-title")).ToHaveTextAsync("Quản lý Điểm danh");
        await Expect(page.Locator(".attendance-heading")).ToBeHiddenAsync();
        await page.Locator("#attendance-search").FillAsync("lab-filter");
        await page.Locator("#attendance-filter-status").SelectOptionAsync("open");
        await page.Locator("#attendance-selection button[type=submit]").ClickAsync();
        await Expect(page.Locator(".attendance-session-card")).ToHaveCountAsync(1);
        await page.ReloadAsync();
        await Expect(page.Locator("#attendance-search")).ToHaveValueAsync("lab-filter");
        await page.Locator("#attendance-search").FillAsync("không tồn tại");
        await page.Locator("#attendance-selection button[type=submit]").ClickAsync();
        await Expect(page.Locator(".attendance-session-card")).ToHaveCountAsync(0);
        await page.GoBackAsync();
        await Expect(page.Locator("#attendance-search")).ToHaveValueAsync("lab-filter");
        await Expect(page.Locator(".attendance-session-card")).ToHaveCountAsync(1);
        await page.Locator(".attendance-session-link").ClickAsync();
        await page.Locator("a[data-attendance-navigation]").First.ClickAsync();
        await Expect(page.Locator("#attendance-filter-status")).ToHaveValueAsync("open");
        await CheckFilterLayoutAsync(page, "teacher-attendance", "#attendance-selection");
        await page.GetByRole(AriaRole.Link, new() { Name = "Đặt lại", Exact = true }).ClickAsync();
        await Expect(page.Locator(".attendance-session-card")).ToHaveCountAsync(2);

        await page.GotoAsync("/Teacher/Notifications");
        await page.Locator("#sent-search").FillAsync("ôn tập [100%_]");
        await page.Locator(".announcement-filter button[type=submit]").ClickAsync();
        await Expect(page.Locator(".announcement-item")).ToHaveCountAsync(11);
        await Expect(page.Locator(".announcement-body").First).ToBeHiddenAsync();
        await page.Locator(".announcement-details summary").First.ClickAsync();
        await Expect(page.Locator(".announcement-body").First).ToBeVisibleAsync();
        await CheckFilterLayoutAsync(page, "teacher-notifications", ".announcement-filter");
        await page.Locator("#sent-search").FillAsync("không tồn tại");
        await page.Locator(".announcement-filter button[type=submit]").ClickAsync();
        await Expect(page.Locator(".announcement-item")).ToHaveCountAsync(0);
        await page.GoBackAsync();
        await Expect(page.Locator("#sent-search")).ToHaveValueAsync("ôn tập [100%_]");
        await Expect(page.Locator(".announcement-item")).ToHaveCountAsync(11);
        await page.GetByRole(AriaRole.Link, new() { Name = "Đặt lại", Exact = true }).ClickAsync();
        await Expect(page.Locator("#sent-search")).ToHaveValueAsync("");

        await context.ClearCookiesAsync();
        await BrowserLoginAsync(page, data.AdminEmail);
        await page.GotoAsync("/Admin/Notifications");
        await page.Locator("#sent-search").FillAsync("filter");
        await page.Locator("#sent-audience").SelectOptionAsync("School");
        await page.Locator(".announcement-filter button[type=submit]").ClickAsync();
        await Expect(page.Locator(".announcement-item")).ToHaveCountAsync(1);
        await Expect(page.Locator(".announcement-item")).ToContainTextAsync("Bảo trì Filter");
        await CheckFilterLayoutAsync(page, "admin-notifications", ".announcement-filter");

        await context.ClearCookiesAsync();
        await BrowserLoginAsync(page, data.Data.StudentEmail);
        await page.GotoAsync("/Notifications");
        await page.Locator("#notification-search").FillAsync("ôn tập [100%_]");
        await page.Locator("#notification-filter-status").SelectOptionAsync("");
        await page.Locator(".notification-search-form button[type=submit]").ClickAsync();
        await Expect(page.Locator(".notification-card")).ToHaveCountAsync(20);
        await page.Locator(".notification-pagination").GetByRole(AriaRole.Link, new() { Name = "Sau" }).ClickAsync();
        await Expect(page.Locator(".notification-card")).ToHaveCountAsync(3);
        await Expect(page.Locator("#notification-search")).ToHaveValueAsync("ôn tập [100%_]");
        await page.Locator("#notification-filter-status").SelectOptionAsync("read");
        await page.Locator(".notification-search-form button[type=submit]").ClickAsync();
        await Expect(page.Locator(".notification-card")).ToHaveCountAsync(8);
        await Expect(page.Locator(".notification-card.is-unread")).ToHaveCountAsync(0);
        await page.ReloadAsync();
        await Expect(page.Locator("#notification-filter-status")).ToHaveValueAsync("read");
        await page.Locator("#notification-search").FillAsync("không tồn tại");
        await page.Locator(".notification-search-form button[type=submit]").ClickAsync();
        await Expect(page.Locator(".notification-card")).ToHaveCountAsync(0);
        await page.GoBackAsync();
        await Expect(page.Locator("#notification-search")).ToHaveValueAsync("ôn tập [100%_]");
        await Expect(page.Locator("#notification-filter-status")).ToHaveValueAsync("read");
        await Expect(page.Locator(".notification-card")).ToHaveCountAsync(8);
        await CheckFilterLayoutAsync(page, "student-notifications", ".notification-search-form");
        await page.GetByRole(AriaRole.Link, new() { Name = "Đặt lại", Exact = true }).ClickAsync();
        await Expect(page.Locator("#notification-search")).ToHaveValueAsync("");
        await Expect(page.Locator("#notification-filter-status")).ToHaveValueAsync("");
        var unread = int.Parse(await page.Locator("[data-unread-count]").InnerTextAsync());
        await page.Locator(".notification-card.is-unread summary").First.ClickAsync();
        await page.Locator(".notification-card.is-unread details[open] .notification-read-form button").ClickAsync();
        await Expect(page.Locator("[data-unread-count]")).ToHaveTextAsync((unread - 1).ToString());

        await using (var db = _fixture.CreateContext())
        {
            db.ClassSessions.Add(new ClassSession { ClassId = data.Data.Class.ClassId, Date = new(2027, 1, 6), SlotNumber = 1, StartTime = new(7, 15), EndTime = new(9, 15), Room = "NEXT-YEAR" });
            await db.SaveChangesAsync();
        }
        await page.GotoAsync("/Student/Schedule?week=2026-11-30");
        await Expect(page.Locator("[data-week-submit]")).ToBeHiddenAsync();
        await page.Locator("#schedule-year").SelectOptionAsync("2027");
        await Expect(page.Locator(".timetable-card")).ToContainTextAsync("NEXT-YEAR");
        await Expect(page.Locator("#schedule-year")).ToHaveValueAsync("2027");
        await page.Locator("#schedule-week").SelectOptionAsync("2026-11-30");
        await Expect(page.Locator("#schedule-year")).ToHaveValueAsync("2026");
        await Expect(page.Locator(".timetable-card").Filter(new() { HasText = "P201" })).ToHaveCountAsync(1);
    }

    private static async Task BrowserLoginAsync(IPage page, string email)
    {
        await page.GotoAsync("/Login");
        await page.Locator("input[name='Login.Email']").FillAsync(email);
        await page.Locator("input[name='Login.Password']").FillAsync("test-password-123");
        await page.Locator("input[name='Login.Password']").PressAsync("Enter");
        await page.WaitForURLAsync("**/Dashboard");
    }

    private static async Task CheckFilterLayoutAsync(IPage page, string name, string selector)
    {
        var directory = Environment.GetEnvironmentVariable("SIMS_FILTER_UI_ARTIFACTS");
        foreach (var width in new[] { 1440, 320, 375, 414, 768 })
        {
            await page.SetViewportSizeAsync(width, 1000);
            await page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");
            await page.EvaluateAsync("document.getAnimations().filter(a => a.effect?.getComputedTiming().iterations !== Infinity).forEach(a => a.finish())");
            if (width < 768) await Expect(page.Locator("#sidebar")).Not.ToBeInViewportAsync();
            await Expect(page.Locator(selector)).ToBeVisibleAsync();
            Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth + 1"), $"{name} tràn ngang ở {width}px");
            Assert.True(await page.Locator(selector).EvaluateAsync<bool>("form => [...form.querySelectorAll('input:not([type=hidden]),select,button,a')].every(e => e.getBoundingClientRect().height >= 43.5)"), $"{name} có điều khiển nhỏ ở {width}px");
            if (directory != null && width is 1440 or 375)
            {
                Directory.CreateDirectory(directory);
                await page.ScreenshotAsync(new() { Path = Path.Combine(directory, $"{name}-{width}.png"), FullPage = true });
            }
        }
        await page.SetViewportSizeAsync(1440, 1000);
    }
}
