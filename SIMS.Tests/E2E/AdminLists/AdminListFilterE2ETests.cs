using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;
using static Microsoft.Playwright.Assertions;

namespace SIMS.Tests.E2E.AdminLists;

/// <summary>
/// Admin: tìm tự chạy + bộ lọc nhanh trên Quản lý chuyên ngành / môn học / lớp học (không tải lại trang),
/// rồi ở Chi tiết lớp tìm SV tự chạy, tick qua 2 lần tìm khác nhau và xếp cả 2 vào lớp.
/// </summary>
[Collection(HieuE2ECollection.Name)]
[Trait("Category", "E2E")]
public sealed class AdminListFilterE2ETests
{
    private readonly HieuE2EFixture _fixture;

    public AdminListFilterE2ETests(HieuE2EFixture fixture)
    {
        _fixture = fixture;
    }

    private static ILocator Rows(IPage page) => page.Locator("[data-list-results] tbody tr:not(:has([data-list-empty]))");

    private static async Task MarkNoReloadAsync(IPage page) => await page.EvaluateAsync("() => window.__noReload = true");

    private static async Task AssertNoReloadAsync(IPage page) =>
        Assert.True(await page.EvaluateAsync<bool>("() => window.__noReload === true"), "Trang đã bị tải lại");

    [Fact]
    public async Task Admin_SearchesAndQuickFiltersThreeLists_ThenEnrollsStudentsPickedAcrossSearches()
    {
        var tag = "E" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        int majorId, classId;
        await using (var db = _fixture.Factory.CreateDbContext())
        {
            var major = new Major { Code = tag + "A", Name = "Ngành E2E " + tag };
            db.Majors.AddRange(major, new Major { Code = tag + "B", Name = "Ngành trống " + tag });
            await db.SaveChangesAsync();
            majorId = major.MajorId;
            var subject = new Subject { Code = tag + "S", Name = "Môn E2E " + tag, MajorId = major.MajorId, Credits = 3 };
            db.Subjects.Add(subject);
            var hash = (await db.Users.SingleAsync(u => u.Email == HieuAdminClient.AdminEmail)).HashPassword;
            db.Users.AddRange(new[] { "Alpha", "Beta" }.Select((name, i) => new User
            {
                Email = $"{tag.ToLowerInvariant()}{i + 1}@sims.edu", FullName = $"{name} {tag}", StudentCode = $"{tag}{i + 1}",
                Role = Roles.Student, HashPassword = hash, MajorId = major.MajorId
            }));
            await db.SaveChangesAsync();
            var room = new ClassRoom { Code = tag + "C", SubjectId = subject.SubjectId, MajorId = major.MajorId, Capacity = 30, Status = 1,
                StartDate = DateTime.Today.AddDays(-2), EndDate = DateTime.Today.AddDays(30), Semester = "2099.1" };
            db.ClassRooms.Add(room);
            await db.SaveChangesAsync();
            classId = room.ClassId;
        }
        var page = await _fixture.NewPageAsync();

        await page.GotoAsync("/Major");
        await Expect(page).ToHaveURLAsync(new Regex("/Login"));
        await page.FillAsync("#Login_Email", HieuAdminClient.AdminEmail);
        await page.FillAsync("#Login_Password", HieuAdminClient.SeedPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();

        // ---- Quản lý chuyên ngành ----
        await page.ClickAsync("a.nav-link[href='/Major']");
        await Expect(page).ToHaveTitleAsync(new Regex("^Quản lý chuyên ngành"));
        await MarkNoReloadAsync(page);
        await page.Locator("#majorSearch").PressSequentiallyAsync(tag);
        await Expect(Rows(page)).ToHaveCountAsync(2);
        await Expect(page.Locator("#majorSearch")).ToBeFocusedAsync();
        await page.Locator("[data-list-chip='Empty']").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(Rows(page)).ToContainTextAsync(tag + "B");
        await Expect(page.Locator("[data-list-chip='Empty'] [data-list-count]")).ToHaveTextAsync("1");
        await Expect(page).ToHaveURLAsync(new Regex($"q={tag}.*filter=Empty"));
        await AssertNoReloadAsync(page);

        // ---- Quản lý môn học ----
        await page.ClickAsync("a.nav-link[href='/Subject']");
        await Expect(page).ToHaveTitleAsync(new Regex("^Quản lý môn học"));
        await MarkNoReloadAsync(page);
        await page.Locator("#subjectSearch").PressSequentiallyAsync(tag);
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await page.SelectOptionAsync("#subjectMajor", majorId.ToString());
        await Expect(page).ToHaveURLAsync(new Regex($"major={majorId}"));
        await page.Locator("[data-list-chip='NoClasses']").ClickAsync();
        await Expect(page.Locator("[data-list-empty]")).ToHaveTextAsync("Không tìm thấy môn học phù hợp.");
        await page.Locator("[data-list-chip='Teaching']").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(Rows(page)).ToContainTextAsync(tag + "S");
        await AssertNoReloadAsync(page);

        // ---- Quản lý lớp học ----
        await page.ClickAsync("a.nav-link[href='/Class']");
        await Expect(page).ToHaveTitleAsync(new Regex("^Quản lý lớp học"));
        await MarkNoReloadAsync(page);
        await page.Locator("#classSearch").PressSequentiallyAsync(tag);
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await page.Locator("[data-list-chip='Ongoing']").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await page.Locator("[data-list-chip='Full']").ClickAsync();
        await Expect(page.Locator("[data-list-empty]")).ToHaveTextAsync("Không tìm thấy lớp học phù hợp.");
        await page.Locator("[data-list-reset]").ClickAsync();
        await Expect(page.Locator("#classSearch")).ToHaveValueAsync("");
        await Expect(page.Locator("[data-list-chip=''][aria-current='true']")).ToHaveCountAsync(1);
        await AssertNoReloadAsync(page);

        // ---- Chi tiết lớp: tìm SV tự chạy, tick qua 2 lần tìm, xếp cả 2 ----
        await page.GotoAsync($"/Class/Details/{classId}");
        await MarkNoReloadAsync(page);
        var options = page.Locator("#enrollForm label:has(.enroll-chk)");
        await page.Locator("#enrollSearch").PressSequentiallyAsync(tag + "1");
        await Expect(options).ToHaveCountAsync(1);
        await Expect(options).ToContainTextAsync("Alpha " + tag);
        await options.Locator(".enroll-chk").CheckAsync();
        await Expect(page.Locator("[data-enroll-selected]")).ToHaveTextAsync("Đã chọn 1 SV");

        await page.Locator("#enrollSearch").FillAsync("");
        await page.Locator("#enrollSearch").PressSequentiallyAsync(tag + "2");
        await Expect(options).ToHaveCountAsync(1);
        await Expect(options).ToContainTextAsync("Beta " + tag);
        await options.Locator(".enroll-chk").CheckAsync();
        await Expect(page.Locator("[data-enroll-selected]")).ToHaveTextAsync("Đã chọn 2 SV");
        await Expect(page).ToHaveURLAsync(new Regex($"q={tag}2"));
        await AssertNoReloadAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Xếp vào lớp" }).ClickAsync();
        await Expect(page.GetByText("Đã xếp 2 sinh viên vào lớp.")).ToBeVisibleAsync();
        await Expect(page.Locator("#enrollSearch")).ToHaveValueAsync(tag + "2");
        await using (var db = _fixture.Factory.CreateDbContext())
            Assert.Equal(2, await db.Enrollments.CountAsync(e => e.ClassId == classId && e.Status == "Active"));
    }
}
