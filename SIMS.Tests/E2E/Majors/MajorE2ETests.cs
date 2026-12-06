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
    public async Task Admin_CreatesEditsAndDeletesMajor_FromMenu()
    {
        var page = await _fixture.NewLoggedInPageAsync();
        var code = "E2E" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();

        // Vào từ menu như người dùng thật.
        await page.ClickAsync("a.nav-link[href='/Major']");
        await page.GetByRole(AriaRole.Link, new() { Name = "Thêm chuyên ngành" }).ClickAsync();

        await page.FillAsync("#Code", code.ToLowerInvariant());
        await page.FillAsync("#Name", "Ngành E2E");
        await page.FillAsync("#Description", "Tạo bằng Playwright");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tạo chuyên ngành" }).ClickAsync();

        var row = page.Locator("tbody tr", new() { HasText = code });
        await Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Major$"));
        await Expect(row).ToContainTextAsync("Ngành E2E");

        // Sửa tên.
        await row.GetByRole(AriaRole.Link, new() { Name = "Sửa" }).ClickAsync();
        await page.FillAsync("#Name", "Ngành E2E đã sửa");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu cập nhật" }).ClickAsync();
        await Expect(row).ToContainTextAsync("Ngành E2E đã sửa");

        // Xóa (chấp nhận hộp thoại xác nhận).
        page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
        await row.GetByRole(AriaRole.Button, new() { Name = "Xóa" }).ClickAsync();
        await Expect(page.Locator("tbody tr", new() { HasText = code })).ToHaveCountAsync(0);
        await Expect(page.GetByText("Đã xóa chuyên ngành.")).ToBeVisibleAsync();

        await page.Context.CloseAsync();
    }
}
