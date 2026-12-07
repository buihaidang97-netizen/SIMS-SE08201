using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Integration.TeacherClasses;

/// <summary>
/// Điểm nối HTTP → TeacherClassController → TeacherClassService → IAttendanceService (Ngọc) → SQL Server thật.
/// Kiểm tra dữ liệu điểm danh ghi từ trang Lớp phụ trách cùng một dạng với module điểm danh của Ngọc (2 chiều).
/// </summary>
[Trait("Category", "SqlServer")]
public sealed class TeacherClassIntegrationTests : IClassFixture<HieuWebAppFactory>
{
    private readonly HieuWebAppFactory _factory;

    public TeacherClassIntegrationTests(HieuWebAppFactory factory)
    {
        _factory = factory;
    }

    private async Task<HieuTeacherClassSeed> SeedAsync()
    {
        _ = _factory.Services; // khởi động host → Program.cs Migrate + DbSeeder tạo DB trước khi seed
        await using var db = _factory.CreateDbContext();
        return await HieuTeacherClassSeed.CreateAsync(db);
    }

    private static Dictionary<string, string> SaveForm(HieuTeacherClassSeed seed, int sessionId, params (int Id, string Status, string Note)[] rows)
    {
        var form = new Dictionary<string, string> { ["ClassId"] = seed.ClassId.ToString(), ["SessionId"] = sessionId.ToString() };
        for (var i = 0; i < rows.Length; i++)
        {
            form[$"Students[{i}].StudentId"] = rows[i].Id.ToString();
            form[$"Students[{i}].Status"] = rows[i].Status;
            form[$"Students[{i}].Note"] = rows[i].Note;
        }
        return form;
    }

    [Fact]
    public async Task Teacher_SeesOwnClassInList_AndDetailsRendersTodaySheet_OtherTeacherGets403()
    {
        var seed = await SeedAsync();
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);

        var list = await teacher.GetHtmlAsync("/TeacherClass");
        var details = await teacher.GetHtmlAsync($"/TeacherClass/Details/{seed.ClassId}");

        Assert.Contains(seed.ClassCode, list);
        Assert.Contains("Lưu điểm danh", details);
        Assert.Contains("Buổi 2 — Hôm nay", details);
        Assert.Contains($"name=\"SessionId\" value=\"{seed.TodaySessionId}\"", details);
        Assert.Contains("Nguyễn Văn Điểm", details);

        var other = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.OtherTeacherEmail);
        var forbidden = await other.Http.GetAsync($"/TeacherClass/Details/{seed.ClassId}");
        Assert.Equal(HttpStatusCode.Redirect, forbidden.StatusCode);
        Assert.Contains("/Login/Denied", forbidden.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task SaveOnTeacherPage_StoresSameFormatAsNgocModule_AndNgocSheetReadsItBack()
    {
        var seed = await SeedAsync();
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);

        var response = await teacher.PostFormAsync($"/TeacherClass/Details/{seed.ClassId}", "/TeacherClass/SaveAttendance",
            SaveForm(seed, seed.TodaySessionId, (seed.StudentAId, "P", ""), (seed.StudentBId, "L", "  Kẹt xe  ")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Đã lưu điểm danh 2 sinh viên.", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));

        await using (var db = _factory.CreateDbContext())
        {
            var rows = await db.Attendances.AsNoTracking().Where(a => a.ClassSessionId == seed.TodaySessionId).OrderBy(a => a.UserId).ToListAsync();
            Assert.Equal([(seed.StudentAId, "P", (string?)null), (seed.StudentBId, "L", "Kẹt xe")], rows.Select(r => (r.UserId, r.Status, r.Note)));
        }

        using var scope = _factory.Services.CreateScope();
        var sheet = await scope.ServiceProvider.GetRequiredService<IAttendanceService>().GetSheetAsync(seed.TeacherId, seed.ClassId, seed.TodaySessionId);
        Assert.True(sheet.Succeeded);
        Assert.Equal([("P", (string?)null), ("L", "Kẹt xe")],
            sheet.Data!.Students.OrderBy(s => s.StudentId).Select(s => (s.Status, s.Note)));
    }

    [Fact]
    public async Task SavedByNgocModule_ShowsOnTeacherBoard_AndEditingUpdatesSameRows()
    {
        var seed = await SeedAsync();
        using (var scope = _factory.Services.CreateScope())
        {
            var saved = await scope.ServiceProvider.GetRequiredService<IAttendanceService>().SaveAsync(seed.TeacherId,
                new SaveAttendanceRequest(seed.ClassId, seed.PastSessionId,
                    [new(seed.StudentAId, "A", "Ốm"), new(seed.StudentBId, "P", null)]));
            Assert.True(saved.Succeeded);
        }
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);

        var board = await teacher.GetHtmlAsync($"/TeacherClass/Board/{seed.ClassId}?session={seed.PastSessionId}");
        Assert.Contains("data-original-status=\"A\" data-original-note=\"Ốm\"", board);
        Assert.Contains("Có mặt 1 · Muộn 0 · Vắng 1", board);

        var response = await teacher.PostFormAsync($"/TeacherClass/Details/{seed.ClassId}", "/TeacherClass/SaveAttendance",
            SaveForm(seed, seed.PastSessionId, (seed.StudentAId, "L", "Ốm, vào muộn"), (seed.StudentBId, "P", "")));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var db = _factory.CreateDbContext();
        var rows = await db.Attendances.AsNoTracking().Where(a => a.ClassSessionId == seed.PastSessionId).OrderBy(a => a.UserId).ToListAsync();
        Assert.Equal([(seed.StudentAId, "L", (string?)"Ốm, vào muộn"), (seed.StudentBId, "P", null)], rows.Select(r => (r.UserId, r.Status, r.Note)));
    }

    [Fact]
    public async Task Save_WithoutAntiforgery_400_UpcomingSession_409_StudentDenied_NoRowsWritten()
    {
        var seed = await SeedAsync();
        var teacher = await HieuAdminClient.LoginAsync(_factory, HieuTeacherClassSeed.TeacherEmail);

        var noToken = await teacher.Http.PostAsync("/TeacherClass/SaveAttendance",
            new FormUrlEncodedContent(SaveForm(seed, seed.TodaySessionId, (seed.StudentAId, "P", ""), (seed.StudentBId, "P", ""))));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);

        var upcoming = await teacher.PostFormAsync($"/TeacherClass/Details/{seed.ClassId}", "/TeacherClass/SaveAttendance",
            SaveForm(seed, seed.UpcomingSessionId, (seed.StudentAId, "P", ""), (seed.StudentBId, "P", "")));
        Assert.Equal(HttpStatusCode.Conflict, upcoming.StatusCode);
        Assert.Contains("Chưa tới ngày học", await upcoming.Content.ReadAsStringAsync());

        var student = await HieuAdminClient.LoginAsync(_factory, HieuAdminClient.StudentEmail);
        var denied = await student.Http.GetAsync("/TeacherClass");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.Contains("/Login/Denied", denied.Headers.Location!.OriginalString);

        await using var db = _factory.CreateDbContext();
        Assert.False(await db.Attendances.AnyAsync(a => a.ClassSessionId == seed.TodaySessionId || a.ClassSessionId == seed.UpcomingSessionId));
    }
}
