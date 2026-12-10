using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Integration.Classes;

/// <summary>
/// Điểm nối HTTP → ClassController → ClassService → ClassRepository → SQL Server thật
/// (DB riêng có DbSeeder: lớp CLS01..CLS15, mỗi lớp 1 buổi tháng 12/2026 đã điểm danh, 1 SV).
/// </summary>
[Trait("Category", "SqlServer")]
public sealed class ClassIntegrationTests : IClassFixture<HieuWebAppFactory>
{
    private readonly HieuWebAppFactory _factory;

    public ClassIntegrationTests(HieuWebAppFactory factory)
    {
        _factory = factory;
    }

    private static string UniqueCode() => "IT" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

    private async Task<(int MajorId, int SubjectId, int RoomId, string RoomName)> SeedIdsAsync()
    {
        await using var db = _factory.CreateDbContext();
        var subject = await db.Subjects.SingleAsync(s => s.Code == "SUB01");
        var room = await db.Rooms.SingleAsync(r => r.Name == "P305");
        return (subject.MajorId, subject.SubjectId, room.RoomId, room.Name);
    }

    private static Dictionary<string, string> CreateForm(string code, int majorId, int subjectId, int roomId, DateTime start, int total,
        params (DayOfWeek Day, int Slot)[] picks)
    {
        var form = new Dictionary<string, string>
        {
            ["Code"] = code, ["Name"] = "Lớp tích hợp", ["MajorId"] = majorId.ToString(), ["SubjectId"] = subjectId.ToString(),
            ["TeacherId"] = "", ["RoomId"] = roomId.ToString(),
            ["StartDate"] = start.ToString("yyyy-MM-dd"), ["TotalSessions"] = total.ToString()
        };
        for (var i = 0; i < picks.Length; i++)
        {
            form[$"Picks[{i}].Day"] = ((int)picks[i].Day).ToString();
            form[$"Picks[{i}].SlotNumber"] = picks[i].Slot.ToString();
        }
        return form;
    }

    private async Task<ClassRoom> CreateClassAsync(HieuAdminClient admin, DateTime start, int total, params (DayOfWeek, int)[] picks)
    {
        var (majorId, subjectId, roomId, _) = await SeedIdsAsync();
        var code = UniqueCode();
        var response = await admin.PostFormAsync("/Class/Create", "/Class/Create", CreateForm(code, majorId, subjectId, roomId, start, total, picks));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var db = _factory.CreateDbContext();
        return await db.ClassRooms.AsNoTracking().SingleAsync(c => c.Code == code);
    }

    [Fact]
    public async Task Busy_ReturnsSeedSessionInRoom_FromSql()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        int roomId;
        DateTime date;
        int slot;
        string code;
        await using (var db = _factory.CreateDbContext())
        {
            var seed = await (from s in db.ClassSessions join c in db.ClassRooms on s.ClassId equals c.ClassId
                              where c.Code == "CLS01" select new { s.RoomId, s.Date, s.SlotNumber, c.Code }).SingleAsync();
            (roomId, date, slot, code) = (seed.RoomId!.Value, seed.Date, seed.SlotNumber!.Value, seed.Code);
        }

        var json = await admin.Http.GetStringAsync($"/Class/Busy?roomId={roomId}&from={date.AddDays(-3):yyyy-MM-dd}&to={date.AddDays(3):yyyy-MM-dd}");

        var cells = JsonSerializer.Deserialize<JsonElement[]>(json)!;
        Assert.Contains(cells, c => c.GetProperty("date").GetString() == date.ToString("yyyy-MM-dd")
                                    && c.GetProperty("slot").GetInt32() == slot
                                    && c.GetProperty("classCode").GetString() == code
                                    && c.GetProperty("reason").GetString() == "Trùng phòng");
    }

    [Fact]
    public async Task Create_SavesClassAndSessionsWithBothScheduleColumns_AutoCapacityStatus_NullSemester()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        var (majorId, _, roomId, roomName) = await SeedIdsAsync();

        var created = await CreateClassAsync(admin, new DateTime(2027, 3, 1), 4, (DayOfWeek.Monday, 6), (DayOfWeek.Thursday, 6));

        await using var db = _factory.CreateDbContext();
        var slot6 = await db.Slots.SingleAsync(s => s.SlotNumber == 6);
        var sessions = await db.ClassSessions.Where(s => s.ClassId == created.ClassId).OrderBy(s => s.Date).ToListAsync();
        var room = await db.Rooms.SingleAsync(r => r.RoomId == roomId);
        Assert.Equal((majorId, 4, new DateTime(2027, 3, 1), new DateTime(2027, 3, 11)),
            (created.MajorId!.Value, created.TotalSessions, created.StartDate!.Value, created.EndDate!.Value));
        // Không có ô nhập: sức chứa theo phòng, học kỳ để NULL (cột cho phép null), trạng thái theo ngày (chưa tới → Chưa mở).
        Assert.Equal((room.Capacity!.Value, (string?)null, 0), (created.Capacity, created.Semester, created.Status));
        Assert.Equal(4, sessions.Count);
        Assert.All(sessions, s => Assert.Equal((slot6.SlotId, 6, slot6.StartTime, slot6.EndTime, roomId, roomName),
            (s.SlotId!.Value, s.SlotNumber!.Value, s.StartTime!.Value, s.EndTime!.Value, s.RoomId!.Value, s.Room!)));
    }

    [Fact]
    public async Task Create_ConflictWithSeedSession_AsksConfirmation_ThenCreatesWhenConfirmed()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        var (majorId, subjectId, _, _) = await SeedIdsAsync();
        int roomId;
        DateTime date;
        int slot;
        await using (var db = _factory.CreateDbContext())
        {
            var seed = await (from s in db.ClassSessions join c in db.ClassRooms on s.ClassId equals c.ClassId
                              where c.Code == "CLS02" select s).SingleAsync();
            (roomId, date, slot) = (seed.RoomId!.Value, seed.Date, seed.SlotNumber!.Value);
        }
        var code = UniqueCode();

        var response = await admin.PostFormAsync("/Class/Create", "/Class/Create",
            CreateForm(code, majorId, subjectId, roomId, date, 1, (date.DayOfWeek, slot)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Các buổi bị trùng lịch", html);
        Assert.Contains("CLS02", html);
        Assert.Contains("Vẫn tạo lớp", html);
        await using (var check = _factory.CreateDbContext())
            Assert.False(await check.ClassRooms.AnyAsync(c => c.Code == code));

        // Người dùng xác nhận "Vẫn tạo lớp" → lớp được tạo dù trùng.
        var form = CreateForm(code, majorId, subjectId, roomId, date, 1, (date.DayOfWeek, slot));
        form["ConfirmConflicts"] = "true";
        var confirmed = await admin.PostFormAsync("/Class/Create", "/Class/Create", form);
        Assert.Equal(HttpStatusCode.Redirect, confirmed.StatusCode);
        await using var after = _factory.CreateDbContext();
        var created = await after.ClassRooms.SingleAsync(c => c.Code == code);
        Assert.Equal(1, await after.ClassSessions.CountAsync(s => s.ClassId == created.ClassId));
    }

    [Fact]
    public async Task Delete_SeedClassWithData_IsBlocked_ButNewClassIsDeletedWithSessions()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        var created = await CreateClassAsync(admin, new DateTime(2027, 4, 5), 2, (DayOfWeek.Tuesday, 5));
        int seedClassId;
        await using (var db = _factory.CreateDbContext())
            seedClassId = (await db.ClassRooms.SingleAsync(c => c.Code == "CLS03")).ClassId;

        await admin.PostFormAsync("/Class", $"/Class/Delete/{seedClassId}", new Dictionary<string, string>());
        Assert.Contains("Không thể xóa", await admin.GetHtmlAsync("/Class"));
        var deleted = await admin.PostFormAsync("/Class", $"/Class/Delete/{created.ClassId}", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);

        await using var check = _factory.CreateDbContext();
        Assert.True(await check.ClassRooms.AnyAsync(c => c.ClassId == seedClassId));
        Assert.False(await check.ClassRooms.AnyAsync(c => c.ClassId == created.ClassId));
        Assert.False(await check.ClassSessions.AnyAsync(s => s.ClassId == created.ClassId));
    }

    [Fact]
    public async Task Reschedule_UpdatesBothColumns_AndCreatesClassAnnouncementForStudents()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        var created = await CreateClassAsync(admin, new DateTime(2027, 5, 3), 2, (DayOfWeek.Monday, 6));
        int sessionId, studentId, newRoomId;
        await using (var db = _factory.CreateDbContext())
        {
            sessionId = (await db.ClassSessions.Where(s => s.ClassId == created.ClassId).OrderBy(s => s.Date).FirstAsync()).SessionId;
            studentId = (await db.Users.SingleAsync(u => u.Email == HieuAdminClient.StudentEmail)).UserId;
            newRoomId = (await db.Rooms.SingleAsync(r => r.Name == "P304")).RoomId;
            db.Enrollments.Add(new Enrollment { ClassId = created.ClassId, UserId = studentId, Status = "Active" });
            await db.SaveChangesAsync();
        }

        var response = await admin.PostFormAsync($"/Class/Reschedule/{sessionId}", "/Class/Reschedule", new Dictionary<string, string>
        {
            ["SessionId"] = sessionId.ToString(), ["NewDate"] = "2027-05-05", ["SlotNumber"] = "5",
            ["RoomId"] = newRoomId.ToString(), ["Reason"] = "Bảo trì / điều chuyển phòng học"
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var check = _factory.CreateDbContext();
        var session = await check.ClassSessions.SingleAsync(s => s.SessionId == sessionId);
        var slot5 = await check.Slots.SingleAsync(s => s.SlotNumber == 5);
        Assert.Equal((new DateTime(2027, 5, 5), slot5.SlotId, 5, slot5.StartTime, newRoomId, "P304"),
            (session.Date, session.SlotId!.Value, session.SlotNumber!.Value, session.StartTime!.Value, session.RoomId!.Value, session.Room!));
        // Ngày lớp do service tính lại từ các buổi sau khi đổi (buổi 1: 03/05 → 05/05, buổi 2 vẫn 10/05).
        var classRoom = await check.ClassRooms.SingleAsync(c => c.ClassId == created.ClassId);
        Assert.Equal((new DateTime(2027, 5, 5), new DateTime(2027, 5, 10)), (classRoom.StartDate!.Value.Date, classRoom.EndDate!.Value.Date));
        var announcement = await check.Announcements.SingleAsync(a => a.ClassId == created.ClassId);
        Assert.Contains("Đổi lịch buổi 1", announcement.Title);
        Assert.True(await check.AnnouncementRecipients.AnyAsync(r => r.AnnouncementId == announcement.AnnouncementId && r.StudentId == studentId));
    }

    [Fact]
    public async Task Security_StudentAndAnonymousAreRedirected_AndPostWithoutAntiforgeryIsRejected()
    {
        var student = await HieuAdminClient.LoginAsync(_factory, HieuAdminClient.StudentEmail);
        var studentResponse = await student.Http.GetAsync("/Class/Create");
        Assert.Equal(HttpStatusCode.Redirect, studentResponse.StatusCode);
        Assert.Contains("/Login/Denied", studentResponse.Headers.Location?.OriginalString);

        var anonymous = await HieuAdminClient.CreateAnonymous(_factory).GetAsync("/Class/Busy?roomId=1&from=2026-12-01&to=2026-12-07");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.Contains("/Login", anonymous.Headers.Location?.OriginalString);

        var admin = await HieuAdminClient.LoginAsync(_factory);
        var noToken = await admin.Http.PostAsync("/Class/Delete/1", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
    }
}
