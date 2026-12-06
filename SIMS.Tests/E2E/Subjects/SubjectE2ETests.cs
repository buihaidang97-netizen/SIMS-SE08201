using Microsoft.Playwright;
using SIMS.Tests.Helpers.Hieu;
using static Microsoft.Playwright.Assertions;

namespace SIMS.Tests.E2E.Subjects;

/// <summary>Luồng sống của Môn học trên trình duyệt thật: Admin tạo môn có ngành + tiên quyết, thấy trong danh sách.</summary>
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
    public async Task Admin_CreatesSubjectWithMajorAndPrerequisite_ShownInList()
    {
        var page = await _fixture.NewLoggedInPageAsync();
        var code = "E2E" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();

        await page.ClickAsync("a.nav-link[href='/Subject']");
        await page.GetByRole(AriaRole.Link, new() { Name = "Thêm môn học" }).ClickAsync();

        await page.FillAsync("#Code", code);
        await page.FillAsync("#Name", "Môn E2E");
        await page.FillAsync("#Credits", "10");
        var majorLabel = await page.Locator("#MajorId option", new() { HasText = "M01" }).InnerTextAsync();
        await page.SelectOptionAsync("#MajorId", new SelectOptionValue { Label = majorLabel });
        var prerequisiteLabel = await page.Locator("#PrerequisiteId option", new() { HasText = "SUB01" }).InnerTextAsync();
        await page.SelectOptionAsync("#PrerequisiteId", new SelectOptionValue { Label = prerequisiteLabel });
        await page.GetByRole(AriaRole.Button, new() { Name = "Tạo môn học" }).ClickAsync();

        await Expect(page.GetByText($"Đã thêm môn học {code}.")).ToBeVisibleAsync();
        var row = page.Locator("tbody tr", new() { HasText = code });
        await Expect(row).ToContainTextAsync("Môn E2E");
        await Expect(row).ToContainTextAsync("10 TC");
        await Expect(row).ToContainTextAsync("SUB01");
        var majorName = majorLabel.Split('—', 2)[1].Trim();
        await Expect(row).ToContainTextAsync(majorName);

        await page.Context.CloseAsync();
    }
}
