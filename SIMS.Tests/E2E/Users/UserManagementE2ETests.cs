using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;
using static Microsoft.Playwright.Assertions;

namespace SIMS.Tests.E2E.Users;

/// <summary>
/// Luồng sống của Quản lý người dùng trên trình duyệt thật: Admin thêm tài khoản, khóa tài khoản
/// (người bị khóa không vào được hệ thống) và cập nhật thông tin. Dữ liệu tự tạo với mã riêng.
/// </summary>
[Collection(HieuE2ECollection.Name)]
[Trait("Category", "E2E")]
public sealed class UserManagementE2ETests
{
    private readonly HieuE2EFixture _fixture;

    public UserManagementE2ETests(HieuE2EFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Tag() => Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

    private static async Task LoginAsync(IPage page, string email, string password)
    {
        await page.GotoAsync("/Login");
        await page.FillAsync("#Login_Email", email);
        await page.FillAsync("#Login_Password", password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();
    }

    private static async Task OpenUserListAsAdminAsync(IPage page)
    {
        await LoginAsync(page, HieuAdminClient.AdminEmail, HieuAdminClient.SeedPassword);
        await Expect(page.Locator("a.nav-link[href='/Users']")).ToBeVisibleAsync();
        await page.ClickAsync("a.nav-link[href='/Users']");
        await Expect(page).ToHaveURLAsync(new Regex("/Users$"));
    }

    /// <summary>SV đang hoạt động, mật khẩu thật (BCrypt) để có thể đăng nhập.</summary>
    private async Task<(string Email, string Name)> SeedStudentAsync(string tag)
    {
        await using var db = _fixture.Factory.CreateDbContext();
        var email = $"u{tag.ToLowerInvariant()}@sims.edu";
        var name = $"SV E2E {tag}";
        db.Users.Add(new User
        {
            Email = email, FullName = name, StudentCode = "U" + tag, Role = Roles.Student,
            MajorId = db.Majors.First().MajorId, Status = UserStatuses.Active,
            HashPassword = BCrypt.Net.BCrypt.HashPassword(HieuAdminClient.SeedPassword)
        });
        await db.SaveChangesAsync();
        return (email, name);
    }

    [Fact]
    public async Task Admin_CreatesStudentAccount_AccountAppearsActiveInList()
    {
        var tag = Tag();
        var email = $"new{tag.ToLowerInvariant()}@sims.edu";
        var page = await _fixture.NewPageAsync();
        await OpenUserListAsAdminAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Thêm" }).First.ClickAsync();
        await page.FillAsync("#FullName", "Người dùng E2E " + tag);
        await page.FillAsync("#Email", email);
        await page.SelectOptionAsync("#Role", Roles.Student);
        await page.FillAsync("#StudentCode", "N" + tag);
        var major = await page.Locator("#MajorId option:not([value=''])").First.GetAttributeAsync("value");
        await page.SelectOptionAsync("#MajorId", major!);
        await page.FillAsync("#Password", "123456");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu" }).ClickAsync();

        await Expect(page).ToHaveURLAsync(new Regex("/Users$"));
        var row = page.Locator("tbody tr", new() { HasText = email });
        await Expect(row).ToContainTextAsync("Người dùng E2E " + tag);
        await Expect(row).ToContainTextAsync("N" + tag);
        await Expect(row).ToContainTextAsync("Hoạt động");

        await page.Context.CloseAsync();
    }

    [Fact]
    public async Task Admin_LocksAccount_LockedUserCannotEnterSystem()
    {
        var (email, _) = await SeedStudentAsync(Tag());
        var page = await _fixture.NewPageAsync();
        await OpenUserListAsAdminAsync(page);

        var row = page.Locator("tbody tr", new() { HasText = email });
        await row.GetByRole(AriaRole.Button, new() { Name = "Khóa" }).ClickAsync();

        await Expect(page.GetByText("Đã khóa tài khoản.")).ToBeVisibleAsync();
        await Expect(row).ToContainTextAsync("Đã khóa");
        await Expect(row.GetByRole(AriaRole.Button, new() { Name = "Mở khóa" })).ToBeVisibleAsync();

        // Người bị khóa đăng nhập đúng mật khẩu vẫn chỉ thấy trang trạng thái tài khoản.
        var locked = await _fixture.NewPageAsync();
        await LoginAsync(locked, email, HieuAdminClient.SeedPassword);
        await Expect(locked).ToHaveURLAsync(new Regex("/Login/AccountStatus"));

        await locked.Context.CloseAsync();
        await page.Context.CloseAsync();
    }

    [Fact]
    public async Task Admin_UpdatesUserInformation_ListShowsNewData()
    {
        var tag = Tag();
        var (email, name) = await SeedStudentAsync(tag);
        var page = await _fixture.NewPageAsync();
        await OpenUserListAsAdminAsync(page);

        var row = page.Locator("tbody tr", new() { HasText = email });
        await row.GetByRole(AriaRole.Link, new() { Name = "Sửa" }).ClickAsync();
        await Expect(page.Locator("#FullName")).ToHaveValueAsync(name);
        await Expect(page.Locator("#Email")).ToHaveValueAsync(email);

        await page.FillAsync("#FullName", name + " đã sửa");
        await page.FillAsync("#Phone", "0912345678");
        await page.GetByRole(AriaRole.Button, new() { Name = "Lưu" }).ClickAsync();

        await Expect(page.GetByText("Đã cập nhật thông tin người dùng.")).ToBeVisibleAsync();
        await Expect(row).ToContainTextAsync(name + " đã sửa");
        await using var db = _fixture.Factory.CreateDbContext();
        Assert.Equal("0912345678", db.Users.Single(u => u.Email == email).Phone);

        await page.Context.CloseAsync();
    }
}
