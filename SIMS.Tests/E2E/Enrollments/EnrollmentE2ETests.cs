using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;
using static Microsoft.Playwright.Assertions;

namespace SIMS.Tests.E2E.Enrollments;

/// <summary>
/// Luồng sống của Ghi danh trên trình duyệt thật: đăng nhập → chi tiết lớp → tìm SV → tick
/// → Xếp vào lớp → lọc danh sách SV trong lớp → Xóa khỏi lớp. Lớp + SV tự tạo với mã riêng.
/// </summary>
[Collection(HieuE2ECollection.Name)]
[Trait("Category", "E2E")]
public sealed class EnrollmentE2ETests
{
    private readonly HieuE2EFixture _fixture;

    public EnrollmentE2ETests(HieuE2EFixture fixture)
    {
        _fixture = fixture;
    }

    // Lớp chưa mở thuộc ngành của SUB01; 3 SV cùng ngành đang hoạt động, 1 SV ngừng hoạt động, 1 SV khác ngành.
    private async Task<string> SeedAsync(string tag)
    {
        await using var db = _fixture.Factory.CreateDbContext();
        var subject = await db.Subjects.SingleAsync(s => s.Code == "SUB01");
        var otherMajor = await db.Majors.Where(m => m.MajorId != subject.MajorId).Select(m => m.MajorId).FirstAsync();
        db.ClassRooms.Add(new ClassRoom
        {
            Code = "E2EG" + tag, SubjectId = subject.SubjectId, MajorId = subject.MajorId, Capacity = 30,
            StartDate = DateTime.Today.AddDays(30), EndDate = DateTime.Today.AddDays(120)
        });
        (string Name, int Major, string Status)[] students =
        [
            ("Lê Minh Anh", subject.MajorId, UserStatuses.Active),
            ("Phạm Gia Bảo", subject.MajorId, UserStatuses.Active),
            ("Ngô Thùy Chi", subject.MajorId, UserStatuses.Active),
            ("Trịnh Văn Khoa", subject.MajorId, UserStatuses.Inactive),
            ("Mai Đức Long", otherMajor, UserStatuses.Active)
        ];
        db.Users.AddRange(students.Select((s, i) => new User
        {
            StudentCode = $"G{tag}{i + 1}", FullName = s.Name, Email = $"g{tag.ToLowerInvariant()}{i + 1}@sims.edu",
            HashPassword = "x", Role = Roles.Student, MajorId = s.Major, Status = s.Status
        }));
        await db.SaveChangesAsync();
        return "E2EG" + tag;
    }

    [Fact]
    public async Task Admin_LogsInThenEnrollsStudents_FiltersAndRemovesOne()
    {
        var tag = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var code = await SeedAsync(tag);
        var page = await _fixture.NewPageAsync();

        // ---- Đăng nhập ----
        await page.GotoAsync("/Class");
        await Expect(page).ToHaveURLAsync(new Regex("/Login"));
        await page.FillAsync("#Login_Email", HieuAdminClient.AdminEmail);
        await page.FillAsync("#Login_Password", HieuAdminClient.SeedPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập", Exact = true }).ClickAsync();
        await Expect(page.Locator("a.nav-link[href='/Class']")).ToBeVisibleAsync();

        // ---- Chi tiết lớp ----
        await page.ClickAsync("a.nav-link[href='/Class']");
        await page.Locator("tbody tr", new() { HasText = code }).GetByRole(AriaRole.Link, new() { Name = "Chi tiết" }).ClickAsync();
        await Expect(page.GetByText("Sinh viên trong lớp (0)")).ToBeVisibleAsync();

        // ---- Tìm SV: chỉ SV đang hoạt động, đúng ngành của lớp (mặc định lọc theo ngành lớp) ----
        await page.FillAsync("#enrollSearch", "G" + tag);
        await page.PressAsync("#enrollSearch", "Enter");
        var options = page.Locator("#enrollForm label:has(.enroll-chk)");
        await Expect(options).ToHaveCountAsync(3);
        await Expect(page.Locator("[data-enroll-total]")).ToHaveTextAsync("3 SV khả dụng");

        // ---- Tick 2 SV → Xếp vào lớp ----
        await options.Filter(new() { HasText = $"G{tag}1" }).Locator(".enroll-chk").CheckAsync();
        await options.Filter(new() { HasText = $"G{tag}2" }).Locator(".enroll-chk").CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Xếp vào lớp" }).ClickAsync();
        await Expect(page.GetByText("Đã xếp 2 sinh viên vào lớp.")).ToBeVisibleAsync();
        await Expect(page.GetByText("Sinh viên trong lớp (2)")).ToBeVisibleAsync();
        await Expect(options).ToHaveCountAsync(1);

        // ---- Desktop: 2 khung cao cố định bằng nhau dù ít SV, nút "Xếp vào lớp" neo sát đáy khung ----
        await page.WaitForFunctionAsync("document.getAnimations().every(a => a.playState !== 'running')"); // chờ hiệu ứng hiện khung xong
        var enrollBox = (await page.Locator("#enrollPanel").BoundingBoxAsync())!;
        var studentBox = (await page.Locator("#studentPanel").BoundingBoxAsync())!;
        var buttonBox = (await page.GetByRole(AriaRole.Button, new() { Name = "Xếp vào lớp" }).BoundingBoxAsync())!;
        Assert.Equal(420, enrollBox.Height, 1.0);
        Assert.Equal(420, studentBox.Height, 1.0);
        Assert.InRange(enrollBox.Y + enrollBox.Height - (buttonBox.Y + buttonBox.Height), 0, 24);
        var studentSearch = (await page.Locator("#studentSearch").BoundingBoxAsync())!;
        var enrollSearch = (await page.Locator("#enrollSearch").BoundingBoxAsync())!;
        Assert.Equal(studentSearch.Y, enrollSearch.Y, 1.0);
        Assert.Equal(studentSearch.Height, enrollSearch.Height, 1.0);

        // ---- Lọc danh sách SV trong lớp ----
        var rows = page.Locator("#studentList .student-row");
        await page.FillAsync("#studentSearch", "Bảo");
        await Expect(rows.Locator("visible=true")).ToHaveCountAsync(1);
        await Expect(rows.Locator("visible=true")).ToContainTextAsync("Phạm Gia Bảo");
        await page.FillAsync("#studentSearch", "");

        // ---- Xóa khỏi lớp ----
        page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
        await rows.Filter(new() { HasText = "Lê Minh Anh" }).GetByRole(AriaRole.Button, new() { Name = "Xóa" }).ClickAsync();
        await Expect(page.GetByText("Đã xóa sinh viên khỏi lớp.")).ToBeVisibleAsync();
        await Expect(page.GetByText("Sinh viên trong lớp (1)")).ToBeVisibleAsync();
        await Expect(rows).ToHaveCountAsync(1);

        await page.Context.CloseAsync();
    }
}
