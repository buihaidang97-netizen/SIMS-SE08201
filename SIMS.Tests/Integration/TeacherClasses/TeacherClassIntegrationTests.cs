using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Integration.TeacherClasses;

/// <summary>
/// Điểm nối trên SQL Server thật: trang Lớp phụ trách (HIẾU) → nút buổi học → trang Điểm danh (/Attendance, Ngọc)
/// → lưu → quay lại lớp thấy số liệu mới. Dữ liệu attendances do module của Ngọc ghi, trang lớp chỉ đọc.
/// </summary>
[Trait("Category", "SqlServer")]
public sealed partial class TeacherClassIntegrationTests : IClassFixture<HieuWebAppFactory>
{
    private readonly HieuWebAppFactory _factory;

    public TeacherClassIntegrationTests(HieuWebAppFactory factory)
    {
        _factory = factory;
    }

    private async Task<HieuTeacherClassSeed> SeedAsync(int startInDays = 0)
    {
        _ = _factory.Services; // khởi động host → Program.cs Migrate + DbSeeder tạo DB trước khi seed
        await using var db = _factory.CreateDbContext();
        return await HieuTeacherClassSeed.CreateAsync(db, startInDays);
    }

    /// <summary>Href nút buổi học trong trang chi tiết lớp (đã giải mã HTML).</summary>
    private static string SessionLink(string detailsHtml, int sessionId)
    {
        var tag = Regex.Match(detailsHtml, $"<a[^>]*data-open-session=\"{sessionId}\"[^>]*>").Value;
        return WebUtility.HtmlDecode(HrefRegex().Match(tag).Groups[1].Value);
    }

    private static Dictionary<string, string> SaveForm(HieuTeacherClassSeed seed, int sessionId, string? returnUrl,
        params (int Id, string Status, string Note)[] rows)
    {
        var form = new Dictionary<string, string>
        {
            ["ClassRoomId"] = seed.ClassId.ToString(), ["ClassSessionId"] = sessionId.ToString(), ["ReturnUrl"] = returnUrl ?? ""
        };
        for (var i = 0; i < rows.Length; i++)
        {
            form[$"Students[{i}].StudentId"] = rows[i].Id.ToString();
            form[$"Students[{i}].Status"] = rows[i].Status;
            form[$"Students[{i}].Note"] = rows[i].Note;
        }
        return form;
    }

    [Fact]
    public async Task Details_ShowsPrototypeInfo_AndSessionButtonsOpenNgocAttendancePage_OtherTeacherAndStudentDenied()
    {
        var seed = await SeedAsync();
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);

        var list = await teacher.GetHtmlAsync("/TeacherClass");
        var details = await teacher.GetHtmlAsync($"/TeacherClass/Details/{seed.ClassId}");

        Assert.Contains(seed.ClassCode, list);
        Assert.Contains("Danh sách sinh viên & Chuyên cần", details);
        Assert.Contains("Buổi 2 — Hôm nay", details);
        Assert.Contains("Nguyễn Văn Điểm", details);
        Assert.DoesNotContain("<form", Regex.Match(details, "<main.*</main>", RegexOptions.Singleline).Value); // chỉ hiển thị
        Assert.Equal($"/Attendance?classRoomId={seed.ClassId}&classSessionId={seed.TodaySessionId}&returnUrl=%2FTeacherClass%2FDetails%2F{seed.ClassId}",
            SessionLink(details, seed.TodaySessionId));

        var other = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.OtherTeacherEmail);
        var forbidden = await other.Http.GetAsync($"/TeacherClass/Details/{seed.ClassId}");
        Assert.Contains("/Login/Denied", forbidden.Headers.Location!.OriginalString);

        var student = await HieuAdminClient.LoginAsync(_factory, HieuAdminClient.StudentEmail);
        var denied = await student.Http.GetAsync("/TeacherClass");
        Assert.Contains("/Login/Denied", denied.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task List_SearchAndQuickFiltersFromQueryString_FilterOnSqlData()
    {
        var seed = await SeedAsync(); // lớp đang dạy, có buổi hôm nay
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);

        var today = await teacher.GetHtmlAsync($"/TeacherClass?q={seed.ClassCode}&filter=Today");
        var notStarted = await teacher.GetHtmlAsync($"/TeacherClass?q={seed.ClassCode}&filter=NotStarted");
        var other = await teacher.GetHtmlAsync("/TeacherClass?q=KHONG-CO-LOP-NAY");

        Assert.Contains(seed.ClassCode, today);
        Assert.Matches("data-tc-chip=\"Today\"[^>]*aria-current=\"true\"", today);
        Assert.DoesNotContain($">{seed.ClassCode}<", notStarted);
        Assert.Contains("Không có lớp phù hợp.", notStarted);
        // Số đếm theo từ khóa: Tất cả 1 · Đang dạy 1 · Chưa mở 0 · Hôm nay 1.
        Assert.Equal(["1", "1", "0", "1"], Regex.Matches(notStarted, "data-tc-count>([0-9]+)<").Select(m => m.Groups[1].Value));
        Assert.Contains("Không có lớp phù hợp.", other);
    }

    [Fact]
    public async Task FullFlow_DetailsToNgocSheet_SaveOnce_RedirectKeepsReturnUrl_DbRowsAndClassTalliesUpdated()
    {
        var seed = await SeedAsync();
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);
        var details = await teacher.GetHtmlAsync($"/TeacherClass/Details/{seed.ClassId}");
        var sheetUrl = SessionLink(details, seed.TodaySessionId);
        var returnUrl = $"/TeacherClass/Details/{seed.ClassId}";

        // Trang của Ngọc mở đúng buổi: nút Lưu ở tiêu đề (ngoài bảng), "Quay lại lớp" về trang chi tiết.
        var sheet = await teacher.GetHtmlAsync(sheetUrl);
        Assert.Contains("data-attendance-sheet", sheet);
        Assert.Matches("<button[^>]*form=\"attendance-form\"[^>]*data-attendance-submit", sheet);
        Assert.Matches($"<a href=\"{Regex.Escape(returnUrl)}\"[^>]*data-attendance-navigation", sheet);
        Assert.Contains($"name=\"ReturnUrl\" value=\"{returnUrl}\"", sheet);

        var response = await teacher.PostFormAsync(sheetUrl, "/Attendance/Save",
            SaveForm(seed, seed.TodaySessionId, returnUrl, (seed.StudentAId, "P", ""), (seed.StudentBId, "L", "  Kẹt xe  ")));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = WebUtility.UrlDecode(response.Headers.Location!.OriginalString);
        Assert.Contains($"classSessionId={seed.TodaySessionId}", location);
        Assert.Contains($"returnUrl={returnUrl}", location);
        Assert.Contains("Đã lưu điểm danh.", await teacher.GetHtmlAsync(response.Headers.Location!.OriginalString));

        await using (var db = _factory.CreateDbContext())
        {
            var rows = await db.Attendances.AsNoTracking().Where(a => a.ClassSessionId == seed.TodaySessionId).OrderBy(a => a.UserId).ToListAsync();
            Assert.Equal([(seed.StudentAId, "P", (string?)null), (seed.StudentBId, "L", "Kẹt xe")], rows.Select(r => (r.UserId, r.Status, r.Note)));
        }

        var after = await teacher.GetHtmlAsync(returnUrl);
        Assert.Contains("Có mặt 1 · Muộn 1 · Vắng 0", after);
        Assert.Contains("100%", Regex.Match(after, "data-stat-rate>[^<]*<").Value);
    }

    [Fact]
    public async Task SavedByNgocService_ShowsInClassTallies_AndAttendanceRate()
    {
        var seed = await SeedAsync();
        using (var scope = _factory.Services.CreateScope())
        {
            var attendance = scope.ServiceProvider.GetRequiredService<IAttendanceService>();
            Assert.True((await attendance.SaveAsync(seed.TeacherId, new SaveAttendanceRequest(seed.ClassId, seed.PastSessionId,
                [new(seed.StudentAId, "A", "Ốm"), new(seed.StudentBId, "P", null)]))).Succeeded);
            Assert.True((await attendance.SaveAsync(seed.TeacherId, new SaveAttendanceRequest(seed.ClassId, seed.TodaySessionId,
                [new(seed.StudentAId, "A", null), new(seed.StudentBId, "L", null)]))).Succeeded);
        }
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);

        var details = await teacher.GetHtmlAsync($"/TeacherClass/Details/{seed.ClassId}");

        var rowA = Regex.Match(details, $"<tr data-student=\"{seed.StudentAId}\">.*?</tr>", RegexOptions.Singleline).Value;
        Assert.Matches("data-absent>2<", rowA);
        Assert.Contains("bg-rose-50", rowA); // vắng ≥ 2 tô đỏ
        Assert.Contains("50%", Regex.Match(details, "data-stat-rate>[^<]*<").Value); // (P1 + L1) / 4 lượt
        Assert.Contains("1 / 3", details);
    }

    [Fact]
    public async Task NgocSheet_ExternalReturnUrlIsIgnored_AndSaveWithoutAntiforgeryRejected()
    {
        var seed = await SeedAsync();
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);
        var evil = "https://evil.example/phish";
        var sheetUrl = $"/Attendance?classRoomId={seed.ClassId}&classSessionId={seed.TodaySessionId}&returnUrl={Uri.EscapeDataString(evil)}";

        var sheet = await teacher.GetHtmlAsync(sheetUrl);
        Assert.DoesNotContain("evil.example", sheet);
        Assert.Contains("Danh sách buổi học", sheet);

        var response = await teacher.PostFormAsync(sheetUrl, "/Attendance/Save",
            SaveForm(seed, seed.TodaySessionId, evil, (seed.StudentAId, "P", ""), (seed.StudentBId, "P", "")));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.DoesNotContain("evil", WebUtility.UrlDecode(response.Headers.Location!.OriginalString));

        var noToken = await teacher.Http.PostAsync("/Attendance/Save",
            new FormUrlEncodedContent(SaveForm(seed, seed.PastSessionId, null, (seed.StudentAId, "A", ""), (seed.StudentBId, "A", ""))));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        await using var db = _factory.CreateDbContext();
        Assert.False(await db.Attendances.AnyAsync(a => a.ClassSessionId == seed.PastSessionId));
    }

    [Fact]
    public async Task ClassNotStarted_NgocSheetIsReadOnlyWithoutSaveButton_AndPostIsRejected409_NoRows()
    {
        var seed = await SeedAsync(startInDays: 7); // mọi buổi đều sau hôm nay
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);

        var list = await teacher.GetHtmlAsync($"/TeacherClass?q={seed.ClassCode}&filter=NotStarted");
        Assert.Contains(seed.ClassCode, list);
        var details = await teacher.GetHtmlAsync($"/TeacherClass/Details/{seed.ClassId}");
        var sheetUrl = SessionLink(details, seed.PastSessionId);
        Assert.Contains(">Chi tiết<", Regex.Match(details, $"<a[^>]*data-open-session=\"{seed.PastSessionId}\"[^>]*>[^<]*<").Value);

        var sheet = await teacher.GetHtmlAsync(sheetUrl);
        Assert.Contains("data-attendance-locked", sheet);
        Assert.Contains("Buổi học chưa bắt đầu — chỉ xem.", sheet);
        Assert.DoesNotContain("data-attendance-submit", sheet);
        Assert.Contains("data-locked=\"true\"", sheet);
        Assert.Matches("<input[^>]*class=\"attendance-status\"[^>]*disabled", sheet);

        // Gửi thẳng request (bỏ qua giao diện) vẫn bị service chặn.
        var response = await teacher.PostFormAsync(sheetUrl, "/Attendance/Save",
            SaveForm(seed, seed.PastSessionId, null, (seed.StudentAId, "P", ""), (seed.StudentBId, "P", "")));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Buổi học chưa bắt đầu, chưa thể điểm danh.", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        await using var db = _factory.CreateDbContext();
        Assert.False(await db.Attendances.AnyAsync(a => a.ClassSessionId == seed.PastSessionId));
    }

    [Fact]
    public async Task EditAfterFirstSave_ButtonBecomesChinhSua_EditIsLoggedInSql_AdminSeesIt_TeacherCannot()
    {
        var seed = await SeedAsync();
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);
        var returnUrl = $"/TeacherClass/Details/{seed.ClassId}";
        var sheetUrl = SessionLink(await teacher.GetHtmlAsync(returnUrl), seed.TodaySessionId);

        // Lần đầu: không ghi nhật ký; trang lớp đổi nút thành "Chỉnh sửa".
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostFormAsync(sheetUrl, "/Attendance/Save",
            SaveForm(seed, seed.TodaySessionId, returnUrl, (seed.StudentAId, "P", ""), (seed.StudentBId, "P", "")))).StatusCode);
        await using (var db = _factory.CreateDbContext())
            Assert.False(await db.AttendanceEdits.AnyAsync(e => e.ClassSessionId == seed.TodaySessionId));
        var details = await teacher.GetHtmlAsync(returnUrl);
        Assert.Contains(">Chỉnh sửa<", Regex.Match(details, $"<a[^>]*data-open-session=\"{seed.TodaySessionId}\"[^>]*>[^<]*<").Value);

        // Phiếu đã lưu → có hộp xác nhận chỉnh sửa.
        var sheet = await teacher.GetHtmlAsync(sheetUrl);
        Assert.Contains("data-has-saved=\"true\"", sheet);
        Assert.Contains("Buổi này đã được điểm danh trước đó", sheet);

        // Lần sửa: ghi 1 dòng attendance_edits chỉ gồm SV bị đổi.
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostFormAsync(sheetUrl, "/Attendance/Save",
            SaveForm(seed, seed.TodaySessionId, returnUrl, (seed.StudentAId, "A", "Về sớm"), (seed.StudentBId, "P", "")))).StatusCode);
        await using (var db = _factory.CreateDbContext())
        {
            var edit = await db.AttendanceEdits.AsNoTracking().SingleAsync(e => e.ClassSessionId == seed.TodaySessionId);
            Assert.Equal((seed.ClassId, seed.TeacherId, 1), (edit.ClassId, edit.EditorId, edit.ChangedCount));
            Assert.Contains("\"oldStatus\":\"P\"", edit.Details);
            Assert.Contains("\"newStatus\":\"A\"", edit.Details);
        }

        var admin = await HieuAdminClient.LoginAsync(_factory);
        var log = await admin.GetHtmlAsync($"/AttendanceEdits?q={seed.ClassCode}");
        var row = Regex.Match(log, "<tr class=\"align-top\" data-edit-row.*?</tr>", RegexOptions.Singleline).Value;
        Assert.Contains(seed.ClassCode, row);
        Assert.Contains("Tran Thi Teacher", row);
        Assert.Contains("Nguyễn Văn Điểm", row);
        Assert.Matches("Có mặt</span> → <span[^>]*>Vắng", row);
        Assert.Contains("“—” → “Về sớm”", row);

        var denied = await teacher.Http.GetAsync("/AttendanceEdits");
        Assert.Contains("/Login/Denied", denied.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task ListPage_TitleIsQuanLyLopHoc_AndCenteredTeacherName()
    {
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);

        var html = await teacher.GetHtmlAsync("/TeacherClass");

        Assert.Contains("<title>Quản lý lớp học", html);
        Assert.Matches(@"<div class=""[^""]*text-center[^""]*"">\s*<h2[^>]*data-teacher-heading>Giảng viên <span[^>]*>Tran Thi Teacher</span>", html);
        Assert.DoesNotContain("lớp được phân công", html);
    }

    [GeneratedRegex("href=\"([^\"]+)\"")]
    private static partial Regex HrefRegex();
}
