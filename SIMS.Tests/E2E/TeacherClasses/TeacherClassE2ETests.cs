using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using SIMS.Tests.Helpers.Hieu;
using static Microsoft.Playwright.Assertions;

namespace SIMS.Tests.E2E.TeacherClasses;

/// <summary>
/// Luồng sống của Lớp phụ trách: GV đăng nhập → menu Lớp phụ trách → mở lớp → điểm danh buổi hôm nay
/// (chọn trạng thái không tải lại trang, gom thay đổi) → bấm Lưu 1 lần → bảng làm mới, DB có đúng dữ liệu.
/// </summary>
[Collection(HieuE2ECollection.Name)]
[Trait("Category", "E2E")]
public sealed class TeacherClassE2ETests
{
    private readonly HieuE2EFixture _fixture;

    public TeacherClassE2ETests(HieuE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Teacher_LogsIn_OpensClass_MarksTodayWithoutReload_SavesOnceAndBoardRefreshes()
    {
        HieuTeacherClassSeed seed;
        await using (var db = _fixture.Factory.CreateDbContext())
            seed = await HieuTeacherClassSeed.CreateAsync(db);
        var page = await _fixture.NewPageAsync();

        // ---- Đăng nhập ----
        await page.GotoAsync("/TeacherClass");
        await Expect(page).ToHaveURLAsync(new Regex("/Login"));
        await page.FillAsync("#Login_Email", HieuTeacherClassSeed.TeacherEmail);
        await page.FillAsync("#Login_Password", HieuAdminClient.SeedPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();

        // ---- Menu → danh sách → chi tiết ----
        await page.ClickAsync("a.nav-link[href='/TeacherClass']");
        await page.FillAsync("#tcSearch", seed.ClassCode);
        await page.GetByRole(AriaRole.Button, new() { Name = "Lọc" }).ClickAsync();
        await page.Locator(".teacher-class-card", new() { HasText = seed.ClassCode }).ClickAsync();
        await Expect(page.Locator("h2", new() { HasText = seed.ClassCode })).ToBeVisibleAsync();
        await Expect(page.Locator("[data-sheet-label]")).ToContainTextAsync("Buổi 2");
        var save = page.Locator("#saveAttendance");
        // Vừa 1 màn hình: cửa sổ không cuộn, nút Lưu nằm trong khung nhìn (chỉ bảng bên trong cuộn).
        await page.WaitForFunctionAsync("() => document.getAnimations().every(a => a.playState !== 'running')");
        Assert.True(await page.EvaluateAsync<bool>("() => document.scrollingElement.scrollHeight <= window.innerHeight + 1"));
        await Expect(save).ToBeInViewportAsync();
        await Expect(save).ToBeDisabledAsync();

        // ---- Chọn trạng thái: không tải lại trang, đếm thay đổi ----
        await page.EvaluateAsync("() => window.__noReload = true");
        var rows = page.Locator("tr[data-row]");
        await rows.Nth(0).Locator("label.attendance-choice", new() { HasText = "Có mặt" }).ClickAsync();
        await Expect(page.Locator("[data-dirty-count]")).ToContainTextAsync("còn 1 SV chưa chọn");
        await Expect(save).ToBeDisabledAsync();
        await rows.Nth(1).Locator("label.attendance-choice", new() { HasText = "Muộn" }).ClickAsync();
        await rows.Nth(1).Locator("input[name$='.Note']").FillAsync("Kẹt xe");
        await Expect(page.Locator("[data-dirty-count]")).ToHaveTextAsync("2 thay đổi chưa lưu");
        Assert.True(await page.EvaluateAsync<bool>("() => window.__noReload === true"));

        // ---- Lưu 1 lần → bảng làm mới, vẫn cùng trang ----
        await Expect(save).ToBeEnabledAsync();
        await save.ClickAsync();
        await Expect(page.Locator("[data-board-success]")).ToContainTextAsync("Đã lưu điểm danh 2 sinh viên.");
        await Expect(page.Locator("[data-session-row='" + seed.TodaySessionId + "']")).ToContainTextAsync("Có mặt 1 · Muộn 1 · Vắng 0");
        await Expect(save).ToBeDisabledAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => window.__noReload === true"));

        await using var check = _fixture.Factory.CreateDbContext();
        var saved = await check.Attendances.AsNoTracking().Where(a => a.ClassSessionId == seed.TodaySessionId)
            .Select(a => new { a.Status, a.Note }).OrderBy(a => a.Status).ToListAsync();
        Assert.Equal([("L", (string?)"Kẹt xe"), ("P", null)], saved.Select(a => (a.Status, a.Note)));
    }
}
