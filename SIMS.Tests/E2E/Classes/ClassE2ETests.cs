using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SIMS.Tests.Helpers.Hieu;
using static Microsoft.Playwright.Assertions;

namespace SIMS.Tests.E2E.Classes;

/// <summary>
/// Luồng sống của Lớp học trên trình duyệt thật: đăng nhập → mở lớp bằng thời khóa biểu
/// (chọn Ngành trước rồi Môn) → xem chi tiết → sửa → đổi lịch 1 buổi → xóa.
/// </summary>
[Collection(HieuE2ECollection.Name)]
[Trait("Category", "E2E")]
public sealed class ClassE2ETests
{
    private readonly HieuE2EFixture _fixture;

    public ClassE2ETests(HieuE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Admin_LogsInThenOpensClassWithTimetable_EditsReschedulesAndDeletes()
    {
        var page = await _fixture.NewPageAsync();
        var code = "E2E" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();

        // ---- Đăng nhập ----
        await page.GotoAsync("/Class");
        await Expect(page).ToHaveURLAsync(new Regex("/Login"));
        await page.FillAsync("#Login_Email", HieuAdminClient.AdminEmail);
        await page.FillAsync("#Login_Password", HieuAdminClient.SeedPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();
        await Expect(page.Locator("a.nav-link[href='/Class']")).ToBeVisibleAsync();

        // ---- Mở lớp: thông tin (Ngành trước, Môn lọc theo ngành) ----
        await page.ClickAsync("a.nav-link[href='/Class']");
        await page.GetByRole(AriaRole.Link, new() { Name = "Mở lớp mới" }).ClickAsync();

        await Expect(page.Locator("#SubjectId")).ToBeDisabledAsync();
        await page.FillAsync("#Code", code);
        await page.FillAsync("#Name", "Lớp E2E");
        var majorValue = await page.Locator("#MajorId option", new() { HasText = "M01" }).First.GetAttributeAsync("value");
        await page.SelectOptionAsync("#MajorId", majorValue!);
        await Expect(page.Locator("#SubjectId")).ToBeEnabledAsync();
        var visibleMajors = await page.Locator("#SubjectId option[data-major]:not([hidden])").EvaluateAllAsync<string[]>("els => els.map(e => e.dataset.major)");
        Assert.NotEmpty(visibleMajors);
        Assert.All(visibleMajors, m => Assert.Equal(majorValue, m));
        await page.SelectOptionAsync("#SubjectId", new SelectOptionValue { Label = await page.Locator("#SubjectId option", new() { HasText = "SUB01" }).First.InnerTextAsync() });
        await page.SelectOptionAsync("#RoomId", new SelectOptionValue { Label = await page.Locator("#RoomId option", new() { HasText = "P305" }).First.InnerTextAsync() });
        await Expect(page.Locator("#Capacity")).ToHaveCountAsync(0); // sức chứa, học kỳ, trạng thái do hệ thống tự xác định
        await Expect(page.Locator("#Semester")).ToHaveCountAsync(0);
        await page.FillAsync("#StartDate", "2027-02-01"); // Thứ 2
        await page.Locator("#StartDate").DispatchEventAsync("change");
        await page.FillAsync("#TotalSessions", "4");

        // ---- Thời khóa biểu: bấm Thứ 2 Ca 6 và Thứ 5 Ca 6 → tự điền đủ 4 buổi ----
        await page.ClickAsync("td[data-day='1'][data-slot='6']");
        await page.ClickAsync("td[data-day='4'][data-slot='6']");
        await Expect(page.Locator("[data-tt-summary]")).ToHaveTextAsync("Đã xếp 4/4 buổi · Kết thúc 11/02/2027");
        await Expect(page.Locator("[data-tt-week]")).ToHaveTextAsync("Tuần 1/2");
        await Expect(page.Locator("td[data-day='4'][data-slot='6']")).ToHaveTextAsync("Buổi 2");
        var summaryRows = page.Locator("[data-tt-list] tr");
        await Expect(summaryRows).ToHaveCountAsync(4);
        await Expect(summaryRows.Nth(1).Locator("td")).ToHaveTextAsync(["2", "Thứ 5", "04/02/2027", "Ca 6", "19:15–21:15", "P305"]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Mở lớp học" }).ClickAsync();

        // ---- Chi tiết: 4 buổi đúng lịch ----
        await Expect(page.GetByText($"Đã mở lớp {code} với 4 buổi học.")).ToBeVisibleAsync();
        var sessionRows = page.Locator("#sessionTable tbody tr");
        await Expect(sessionRows).ToHaveCountAsync(4);
        await Expect(sessionRows.First).ToContainTextAsync("01/02/2027");
        await Expect(sessionRows.First).ToContainTextAsync("Ca 6");
        await Expect(sessionRows.First).ToContainTextAsync("P305");

        // ---- Sửa: form điền sẵn, đổi tên ----
        await page.GetByRole(AriaRole.Link, new() { Name = "Sửa lớp" }).ClickAsync();
        await Expect(page.Locator("#Code")).ToHaveValueAsync(code);
        await page.FillAsync("#Name", "Lớp E2E đã sửa");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu thay đổi" }).ClickAsync();
        await Expect(page.GetByText($"Đã cập nhật lớp {code}.")).ToBeVisibleAsync();
        await Expect(page.Locator("h2")).ToContainTextAsync("Lớp E2E đã sửa");

        // ---- Đổi lịch buổi 1 sang 03/02/2027 Ca 5 ----
        await sessionRows.First.GetByRole(AriaRole.Link, new() { Name = "Đổi lịch" }).ClickAsync();
        await page.FillAsync("#NewDate", "2027-02-03");
        await page.SelectOptionAsync("#SlotNumber", "5");
        await page.SelectOptionAsync("#Reason", new SelectOptionValue { Index = 1 });
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu & Gửi thông báo" }).ClickAsync();
        await Expect(page.GetByText(new Regex("Đã đổi lịch buổi 1"))).ToBeVisibleAsync();
        await Expect(sessionRows.First).ToContainTextAsync("03/02/2027");
        await Expect(sessionRows.First).ToContainTextAsync("Ca 5");

        // ---- Xóa lớp (chưa có dữ liệu) từ danh sách: trang chi tiết theo prototype không có nút xóa ----
        page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Quay lại" }).ClickAsync();
        await page.Locator("tbody tr", new() { HasText = code }).GetByRole(AriaRole.Button, new() { Name = "Xóa" }).ClickAsync();
        await Expect(page.GetByText("Đã xóa lớp học.")).ToBeVisibleAsync();
        await Expect(page.Locator("tbody tr", new() { HasText = code })).ToHaveCountAsync(0);

        await page.Context.CloseAsync();
    }

    [Fact]
    public async Task Admin_CreatesClassDespiteConflict_AfterConfirmDialog()
    {
        var page = await _fixture.NewPageAsync();
        var code = "E2EC" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();

        await page.GotoAsync("/Login");
        await page.FillAsync("#Login_Email", HieuAdminClient.AdminEmail);
        await page.FillAsync("#Login_Password", HieuAdminClient.SeedPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/Dashboard"));

        // Lớp seed CLS01 học phòng P101, Thứ 4 02/12/2026, Ca 1. Bắt đầu từ Thứ 4 25/11 → tuần 2 bị trùng.
        await page.GotoAsync("/Class/Create");
        await page.FillAsync("#Code", code);
        await page.SelectOptionAsync("#MajorId", (await page.Locator("#MajorId option", new() { HasText = "M01" }).First.GetAttributeAsync("value"))!);
        await page.SelectOptionAsync("#SubjectId", new SelectOptionValue { Label = await page.Locator("#SubjectId option", new() { HasText = "SUB01" }).First.InnerTextAsync() });
        await page.SelectOptionAsync("#RoomId", new SelectOptionValue { Label = await page.Locator("#RoomId option", new() { HasText = "P101" }).First.InnerTextAsync() });
        await page.FillAsync("#StartDate", "2026-11-25");
        await page.Locator("#StartDate").DispatchEventAsync("change");
        await page.FillAsync("#TotalSessions", "2");
        await page.ClickAsync("td[data-day='3'][data-slot='1']");
        await Expect(page.Locator("[data-tt-conflict]")).ToContainTextAsync("1 buổi trùng lịch");
        await Expect(page.Locator("#classSubmit")).ToBeEnabledAsync();

        string? dialogText = null;
        page.Dialog += async (_, dialog) => { dialogText = dialog.Message; await dialog.AcceptAsync(); };
        await page.GetByRole(AriaRole.Button, new() { Name = "Mở lớp học" }).ClickAsync();

        await Expect(page.GetByText($"Đã mở lớp {code} với 2 buổi học.")).ToBeVisibleAsync();
        await Expect(page.GetByText(new Regex("Lớp được tạo dù trùng lịch 1 buổi"))).ToBeVisibleAsync();
        Assert.Contains("Bạn vẫn muốn tạo lớp?", dialogText);

        await page.Context.CloseAsync();
    }
}
