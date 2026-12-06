using Microsoft.Playwright;
using SIMS.Tests.Helpers.Hieu;
using static Microsoft.Playwright.Assertions;

namespace SIMS.Tests.E2E.Majors;

/// <summary>Luồng sống của Chuyên ngành trên trình duyệt thật: Admin thêm → sửa → xóa.</summary>
[Collection(HieuE2ECollection.Name)]
[Trait("Category", "E2E")]
public sealed class MajorE2ETests
{
    private readonly HieuE2EFixture _fixture;

    public MajorE2ETests(HieuE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Admin_LogsInThenCreatesEditsAndDeletesMajor()
    {
        var page = await _fixture.NewPageAsync();
        var code = "E2E" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();

        // ---- Đăng nhập: chưa đăng nhập mà vào trang quản lý thì bị đưa về màn đăng nhập ----
        await page.GotoAsync("/Major");
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Login"));
        await page.FillAsync("#Login_Email", HieuAdminClient.AdminEmail);
        await page.FillAsync("#Login_Password", HieuAdminClient.SeedPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();
        await Expect(page.Locator("a.nav-link[href='/Major']")).ToBeVisibleAsync();

        // ---- Thêm: vào từ menu như người dùng thật ----
        await page.ClickAsync("a.nav-link[href='/Major']");
        await page.GetByRole(AriaRole.Link, new() { Name = "Thêm chuyên ngành" }).ClickAsync();

        await page.FillAsync("#Code", code.ToLowerInvariant());
        await page.FillAsync("#Name", "Ngành E2E");
        await page.FillAsync("#Description", "Tạo bằng Playwright");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tạo chuyên ngành" }).ClickAsync();

        var row = page.Locator("tbody tr", new() { HasText = code });
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Major$"));
        await Expect(page.GetByText("Đã thêm chuyên ngành Ngành E2E.")).ToBeVisibleAsync();
        await Expect(row).ToContainTextAsync("Ngành E2E");
        await Expect(row).ToContainTextAsync("Tạo bằng Playwright");

        // Sửa tên và mô tả; form phải điền sẵn dữ liệu cũ (mã đã được lưu in hoa).
        await row.GetByRole(AriaRole.Link, new() { Name = "Sửa" }).ClickAsync();
        await Expect(page.Locator("#Code")).ToHaveValueAsync(code);
        await Expect(page.Locator("#Name")).ToHaveValueAsync("Ngành E2E");
        await page.FillAsync("#Name", "Ngành E2E đã sửa");
        await page.FillAsync("#Description", "Mô tả đã sửa");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu cập nhật" }).ClickAsync();

        await Expect(page.GetByText("Đã cập nhật chuyên ngành Ngành E2E đã sửa.")).ToBeVisibleAsync();
        await Expect(row).ToContainTextAsync("Ngành E2E đã sửa");
        await Expect(row).ToContainTextAsync("Mô tả đã sửa");

        // Xóa (chấp nhận hộp thoại xác nhận).
        page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
        await row.GetByRole(AriaRole.Button, new() { Name = "Xóa" }).ClickAsync();
        await Expect(page.Locator("tbody tr", new() { HasText = code })).ToHaveCountAsync(0);
        await Expect(page.GetByText("Đã xóa chuyên ngành.")).ToBeVisibleAsync();

        await page.Context.CloseAsync();
    }
}
