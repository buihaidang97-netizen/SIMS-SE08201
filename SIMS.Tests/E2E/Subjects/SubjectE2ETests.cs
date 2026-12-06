using Microsoft.Playwright;
using SIMS.Tests.Helpers.Hieu;
using static Microsoft.Playwright.Assertions;

namespace SIMS.Tests.E2E.Subjects;

/// <summary>Luồng sống của Môn học trên trình duyệt thật: Admin thêm → sửa → xóa.</summary>
[Collection(HieuE2ECollection.Name)]
[Trait("Category", "E2E")]
public sealed class SubjectE2ETests
{
    private readonly HieuE2EFixture _fixture;

    public SubjectE2ETests(HieuE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Admin_LogsInThenCreatesEditsAndDeletesSubject()
    {
        var page = await _fixture.NewPageAsync();
        var code = "E2E" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var row = page.Locator("tbody tr", new() { HasText = code });

        // ---- Đăng nhập từ màn hình đăng nhập ----
        await page.GotoAsync("/Login");
        await page.FillAsync("#Login_Email", HieuAdminClient.AdminEmail);
        await page.FillAsync("#Login_Password", HieuAdminClient.SeedPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Dashboard"));
        await Expect(page.Locator("a.nav-link[href='/Subject']")).ToBeVisibleAsync();

        // ---- Thêm: vào từ menu, chọn ngành M01 + tiên quyết SUB01, 10 tín chỉ ----
        await page.ClickAsync("a.nav-link[href='/Subject']");
        await page.GetByRole(AriaRole.Link, new() { Name = "Thêm môn học" }).ClickAsync();

        await page.FillAsync("#Code", code.ToLowerInvariant());
        await page.FillAsync("#Name", "Môn E2E");
        await page.FillAsync("#Credits", "10");
        var m01 = await SelectByTextAsync(page, "#MajorId", "M01");
        await SelectByTextAsync(page, "#PrerequisiteId", "SUB01");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tạo môn học" }).ClickAsync();

        await Expect(page.GetByText($"Đã thêm môn học {code}.")).ToBeVisibleAsync();
        await Expect(row).ToContainTextAsync("Môn E2E");
        await Expect(row).ToContainTextAsync("10 TC");
        await Expect(row).ToContainTextAsync("SUB01");
        await Expect(row).ToContainTextAsync(MajorName(m01));

        // ---- Sửa: đổi tên, tín chỉ, ngành sang M02 và bỏ tiên quyết ----
        await row.GetByRole(AriaRole.Link, new() { Name = "Sửa" }).ClickAsync();
        await Expect(page.Locator("#Code")).ToHaveValueAsync(code);
        await page.FillAsync("#Name", "Môn E2E đã sửa");
        await page.FillAsync("#Credits", "4");
        var m02 = await SelectByTextAsync(page, "#MajorId", "M02");
        await page.SelectOptionAsync("#PrerequisiteId", new SelectOptionValue { Value = "" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu thay đổi" }).ClickAsync();

        await Expect(page.GetByText($"Đã cập nhật môn học {code}.")).ToBeVisibleAsync();
        await Expect(row).ToContainTextAsync("Môn E2E đã sửa");
        await Expect(row).ToContainTextAsync("4 TC");
        await Expect(row).ToContainTextAsync(MajorName(m02));
        await Expect(row).Not.ToContainTextAsync("SUB01");

        // ---- Xóa: chấp nhận hộp thoại xác nhận ----
        page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
        await row.GetByRole(AriaRole.Button, new() { Name = "Xóa" }).ClickAsync();

        await Expect(page.GetByText("Đã xóa môn học.")).ToBeVisibleAsync();
        await Expect(row).ToHaveCountAsync(0);

        await page.Context.CloseAsync();
    }

    /// <summary>Chọn option có chứa đoạn chữ (vd "M01"), trả về nhãn đầy đủ "M01 — Tên ngành".</summary>
    private static async Task<string> SelectByTextAsync(IPage page, string select, string text)
    {
        var label = await page.Locator($"{select} option", new() { HasText = text }).First.InnerTextAsync();
        await page.SelectOptionAsync(select, new SelectOptionValue { Label = label });
        return label;
    }

    private static string MajorName(string optionLabel) => optionLabel.Split('—', 2)[1].Trim();
}
