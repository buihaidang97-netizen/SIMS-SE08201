using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using SIMS.Tests.Helpers.Hieu;
using static Microsoft.Playwright.Assertions;

namespace SIMS.Tests.E2E.TeacherClasses;

/// <summary>
/// Luồng điểm danh đầy đủ trên trình duyệt thật: GV đăng nhập → Lớp phụ trách (tìm tự chạy + lọc nhanh) → chi tiết lớp → bấm "Điểm danh"
/// buổi hôm nay → trang Điểm danh (Ngọc) vừa 1 màn hình, nút Lưu góc phải → chọn trạng thái (không tải lại) →
/// Lưu 1 lần (phiếu làm mới tại chỗ) → "Quay lại lớp" thấy số liệu mới.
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

    private static Task WaitForAnimationsAsync(IPage page) =>
        page.WaitForFunctionAsync("() => document.getAnimations().every(a => a.playState !== 'running')");

    [Fact]
    public async Task Teacher_FromClassDetails_OpensAttendance_MarksWithoutReload_SavesOnce_BackToClassSeesTallies()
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

        // ---- Lớp phụ trách → chi tiết lớp (chỉ hiển thị thông tin) ----
        await page.ClickAsync("a.nav-link[href='/TeacherClass']");
        await Expect(page.Locator("[data-teacher-heading]")).ToHaveTextAsync("Giảng viên Tran Thi Teacher");
        await Expect(page).ToHaveTitleAsync(new Regex("^Quản lý lớp học"));
        await page.EvaluateAsync("() => window.__listNoReload = true");

        // Tìm kiếm tự chạy khi gõ (không bấm nút, không tải lại trang), ô tìm kiếm giữ focus.
        await page.Locator("#tcSearch").PressSequentiallyAsync(seed.ClassCode);
        await Expect(page.Locator(".teacher-class-card")).ToHaveCountAsync(1);
        await Expect(page.Locator(".teacher-class-card")).ToContainTextAsync(seed.ClassCode);
        await Expect(page.Locator("#tcSearch")).ToBeFocusedAsync();
        await Expect(page).ToHaveURLAsync(new Regex("q=" + seed.ClassCode));

        // Bộ lọc nhanh trong khung tìm kiếm: Chưa mở → không có; Có lịch hôm nay → còn lớp này.
        await page.Locator("[data-tc-chip='NotStarted']").ClickAsync();
        await Expect(page.Locator("[data-tc-empty]")).ToContainTextAsync("Không có lớp phù hợp.");
        await page.Locator("[data-tc-chip='Today']").ClickAsync();
        await Expect(page.Locator("[data-tc-chip='Today']")).ToHaveAttributeAsync("aria-current", "true");
        await Expect(page.Locator(".teacher-class-card", new() { HasText = seed.ClassCode })).ToContainTextAsync("Hôm nay");
        await Expect(page).ToHaveURLAsync(new Regex("filter=Today"));
        Assert.True(await page.EvaluateAsync<bool>("() => window.__listNoReload === true"));

        await page.Locator(".teacher-class-card", new() { HasText = seed.ClassCode }).ClickAsync();
        await Expect(page.Locator("h2", new() { HasText = seed.ClassCode })).ToBeVisibleAsync();
        await Expect(page.Locator("main form")).ToHaveCountAsync(0);
        await Expect(page.Locator($"[data-session-row='{seed.TodaySessionId}']")).ToContainTextAsync("Hôm nay");

        // ---- Bấm "Điểm danh" buổi hôm nay → trang Điểm danh của Ngọc ----
        await page.Locator($"[data-open-session='{seed.TodaySessionId}']").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex(Regex.Escape($"/Attendance?classRoomId={seed.ClassId}&classSessionId={seed.TodaySessionId}&returnUrl=")));
        var save = page.Locator("[data-attendance-submit]");
        await Expect(save).ToBeVisibleAsync();

        // Vừa 1 màn hình: cửa sổ không cuộn, nút Lưu ở góc phải phía trên bảng.
        await WaitForAnimationsAsync(page);
        var fit = await page.EvaluateAsync<string>("() => { const p = document.querySelector('[data-attendance-sheet]').getBoundingClientRect(); return [document.scrollingElement.scrollHeight, window.innerHeight, Math.round(p.top), Math.round(p.height), getComputedStyle(document.querySelector('[data-attendance-sheet]')).getPropertyValue('--attendance-fit-top'), document.querySelector('main').getBoundingClientRect().bottom].join(','); }");
        var parts = fit.Split(',');
        Assert.True(int.Parse(parts[0]) <= int.Parse(parts[1]) + 1, "Trang bị cuộn: " + fit);
        await Expect(save).ToBeInViewportAsync();
        var saveBox = (await save.BoundingBoxAsync())!;
        var tableBox = (await page.Locator(".attendance-sheet").BoundingBoxAsync())!;
        Assert.True(saveBox.Y + saveBox.Height <= tableBox.Y, "Nút Lưu phải nằm trên bảng");
        Assert.True(saveBox.X > page.ViewportSize!.Width / 2, "Nút Lưu phải ở nửa phải màn hình");

        // ---- Chọn trạng thái: không tải lại trang, gom thay đổi ----
        await page.EvaluateAsync("() => window.__noReload = true");
        var rows = page.Locator(".attendance-table tbody tr");
        await rows.Nth(0).Locator("label.attendance-choice", new() { HasText = "Có mặt" }).ClickAsync();
        await rows.Nth(1).Locator("label.attendance-choice", new() { HasText = "Muộn" }).ClickAsync();
        await rows.Nth(1).Locator("textarea.attendance-note").FillAsync("Kẹt xe");
        await Expect(page.Locator(".attendance-unsaved")).ToHaveTextAsync("2 thay đổi chưa lưu");
        await Expect(page.Locator("tr.attendance-row-dirty")).ToHaveCountAsync(2);
        Assert.True(await page.EvaluateAsync<bool>("() => window.__noReload === true"));

        // ---- Lưu 1 lần → phiếu làm mới tại chỗ (không tải lại trang) ----
        await save.ClickAsync();
        await Expect(page.Locator(".attendance-feedback")).ToContainTextAsync("Đã lưu điểm danh.");
        await Expect(page.Locator(".attendance-unsaved")).ToBeHiddenAsync();
        await Expect(page.Locator("tr.attendance-row-dirty")).ToHaveCountAsync(0);
        Assert.True(await page.EvaluateAsync<bool>("() => window.__noReload === true"));

        await using (var check = _fixture.Factory.CreateDbContext())
        {
            var saved = await check.Attendances.AsNoTracking().Where(a => a.ClassSessionId == seed.TodaySessionId)
                .Select(a => new { a.Status, a.Note }).OrderBy(a => a.Status).ToListAsync();
            Assert.Equal([("L", (string?)"Kẹt xe"), ("P", null)], saved.Select(a => (a.Status, a.Note)));
        }

        // ---- Quay lại lớp → số liệu mới ----
        await page.Locator(".prototype-header-actions a[data-attendance-navigation]", new() { HasText = "Quay lại lớp" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"/TeacherClass/Details/{seed.ClassId}$"));
        await Expect(page.Locator($"[data-session-row='{seed.TodaySessionId}']")).ToContainTextAsync("Có mặt 1 · Muộn 1 · Vắng 0");
        await Expect(page.Locator("[data-stat-rate]")).ToHaveTextAsync("100%");

        // ---- Buổi đã điểm danh → nút "Chỉnh sửa"; lưu lại phải xác nhận (báo cáo Admin) ----
        var edit = page.Locator($"[data-open-session='{seed.TodaySessionId}']");
        await Expect(edit).ToHaveTextAsync("Chỉnh sửa");
        await edit.ClickAsync();
        var firstRow = page.Locator(".attendance-table tbody tr").Nth(0);
        await firstRow.Locator("label.attendance-choice", new() { HasText = "Vắng" }).ClickAsync();
        await page.Locator("[data-attendance-submit]").ClickAsync();
        var dialog = page.Locator("dialog[data-edit-confirm]");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog).ToContainTextAsync("Buổi này đã được điểm danh trước đó");
        await Expect(dialog).ToContainTextAsync("báo cáo lên Admin");

        // Hủy → không lưu, vẫn giữ lựa chọn chưa lưu.
        await dialog.Locator("[data-edit-cancel]").ClickAsync();
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(page.Locator(".attendance-unsaved")).ToHaveTextAsync("1 thay đổi chưa lưu");
        await using (var db = _fixture.Factory.CreateDbContext())
        {
            Assert.DoesNotContain("A", await db.Attendances.AsNoTracking().Where(a => a.ClassSessionId == seed.TodaySessionId).Select(a => a.Status).ToListAsync());
            Assert.False(await db.AttendanceEdits.AnyAsync(e => e.ClassSessionId == seed.TodaySessionId));
        }

        // Đồng ý → lưu + ghi nhật ký sửa.
        await page.Locator("[data-attendance-submit]").ClickAsync();
        await dialog.Locator("[data-edit-accept]").ClickAsync();
        await Expect(page.Locator(".attendance-feedback")).ToContainTextAsync("Đã lưu điểm danh.");
        await using (var db = _fixture.Factory.CreateDbContext())
        {
            Assert.Contains("A", await db.Attendances.AsNoTracking().Where(a => a.ClassSessionId == seed.TodaySessionId).Select(a => a.Status).ToListAsync());
            Assert.Equal(1, (await db.AttendanceEdits.AsNoTracking().SingleAsync(e => e.ClassSessionId == seed.TodaySessionId)).ChangedCount);
        }

        // ---- Admin thấy lần sửa trong "Nhật ký sửa điểm danh" ----
        var adminPage = await _fixture.NewPageAsync();
        await adminPage.GotoAsync("/AttendanceEdits");
        await Expect(adminPage).ToHaveURLAsync(new Regex("/Login"));
        await adminPage.FillAsync("#Login_Email", HieuAdminClient.AdminEmail);
        await adminPage.FillAsync("#Login_Password", HieuAdminClient.SeedPassword);
        await adminPage.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();
        await adminPage.ClickAsync("a.nav-link[href='/AttendanceEdits']");
        await adminPage.FillAsync("#editSearch", seed.ClassCode);
        await adminPage.GetByRole(AriaRole.Button, new() { Name = "Lọc", Exact = true }).ClickAsync();
        var logRow = adminPage.Locator("tr[data-edit-row]").First;
        await Expect(logRow).ToContainTextAsync(seed.ClassCode);
        await Expect(logRow).ToContainTextAsync("Tran Thi Teacher");
        await Expect(logRow.Locator("[data-edit-change]")).ToContainTextAsync("Vắng");
    }

    [Fact]
    public async Task Teacher_ClassNotStarted_SessionDetailOpensReadOnlySheet_NoSaveButton()
    {
        HieuTeacherClassSeed seed;
        await using (var db = _fixture.Factory.CreateDbContext())
            seed = await HieuTeacherClassSeed.CreateAsync(db, startInDays: 7); // lớp chưa bắt đầu
        var page = await _fixture.NewPageAsync();

        // ---- Đăng nhập ----
        await page.GotoAsync("/TeacherClass");
        await Expect(page).ToHaveURLAsync(new Regex("/Login"));
        await page.FillAsync("#Login_Email", HieuTeacherClassSeed.TeacherEmail);
        await page.FillAsync("#Login_Password", HieuAdminClient.SeedPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();

        // ---- Lọc nhanh "Chưa mở" + nút Lọc → chi tiết lớp ----
        await page.ClickAsync("a.nav-link[href='/TeacherClass']");
        await page.FillAsync("#tcSearch", seed.ClassCode);
        await page.GetByRole(AriaRole.Button, new() { Name = "Lọc", Exact = true }).ClickAsync();
        await page.Locator("[data-tc-chip='NotStarted']").ClickAsync();
        var card = page.Locator(".teacher-class-card", new() { HasText = seed.ClassCode });
        await Expect(card).ToContainTextAsync("Chưa mở");
        await card.ClickAsync();

        // Buổi đầu tiên còn ở tương lai → nút "Chi tiết".
        var open = page.Locator($"[data-open-session='{seed.PastSessionId}']");
        await Expect(open).ToHaveTextAsync("Chi tiết");
        await open.ClickAsync();

        // ---- Trang Điểm danh chỉ xem: có thông báo, không có nút Lưu, không chọn được trạng thái ----
        await Expect(page).ToHaveURLAsync(new Regex($"classSessionId={seed.PastSessionId}"));
        await Expect(page.Locator("[data-attendance-locked]")).ToContainTextAsync("Buổi học chưa bắt đầu — chỉ xem.");
        await Expect(page.Locator("[data-attendance-submit]")).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-mark-all]")).ToBeHiddenAsync();
        await Expect(page.Locator(".attendance-status").First).ToBeDisabledAsync();
        await Expect(page.Locator("textarea.attendance-note").First).ToBeDisabledAsync();
        await page.Locator(".attendance-table tbody tr").First.Locator("label.attendance-choice", new() { HasText = "Có mặt" }).ClickAsync(new() { Force = true });
        await Expect(page.Locator(".attendance-status:checked")).ToHaveCountAsync(0);

        // Enter trong form cũng không gửi được; DB không có dòng nào.
        await page.Locator("#attendance-form").EvaluateAsync("f => f.requestSubmit ? f.requestSubmit() : f.submit()");
        await Expect(page.Locator("[data-attendance-locked]")).ToBeVisibleAsync();
        await using var check = _fixture.Factory.CreateDbContext();
        Assert.False(await check.Attendances.AnyAsync(a => a.ClassSessionId == seed.PastSessionId));

        // ---- Quay lại lớp ----
        await page.Locator(".prototype-header-actions a[data-attendance-navigation]", new() { HasText = "Quay lại lớp" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"/TeacherClass/Details/{seed.ClassId}$"));
    }
}
