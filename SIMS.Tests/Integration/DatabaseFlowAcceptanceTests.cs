using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SIMS.Models;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;
using SIMS.Tests.Fakes.Observer;

namespace SIMS.Tests.Integration;

[Trait("Category", "SqlServer")]
public sealed class DatabaseFlowAcceptanceTests : IAsyncLifetime
{
    private readonly AttendanceSqlServerFixture _fixture = new();
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 2, 30, 0, TimeSpan.Zero);

    public async Task InitializeAsync()
    {
        await using var db = _fixture.CreateContext();
        Assert.StartsWith("SIMS_AttendanceTests_", db.Database.GetDbConnection().Database);
        Assert.NotEqual("SIMS", db.Database.GetDbConnection().Database);
        await _fixture.InitializeAsync();
    }

    public Task DisposeAsync() => _fixture.DisposeAsync();

    private async Task<FlowData> SeedAsync()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        var password = (await db.Users.FindAsync(data.Class.StudentIds[0]))!.HashPassword;
        var teacher = (await db.Users.FindAsync(data.Class.TeacherId))!;
        var otherTeacher = (await db.Users.FindAsync(data.Class.OtherTeacherId))!;
        teacher.HashPassword = password;
        otherTeacher.HashPassword = password;
        var admin = new User
        {
            Email = $"admin-flow-{Guid.NewGuid():N}@test.invalid",
            FullName = "Admin flow",
            Role = Roles.Admin,
            HashPassword = password
        };
        db.Users.Add(admin);
        var session = (await db.ClassSessions.FindAsync(data.Class.SessionId))!;
        session.Date = new DateTime(2026, 12, 5);
        session.SlotNumber = 2;
        session.StartTime = new TimeOnly(9, 25);
        session.EndTime = new TimeOnly(11, 25);
        session.Room = "P201";
        await db.SaveChangesAsync();
        return new(data, teacher.Email, otherTeacher.Email, admin.Email);
    }

    [Fact]
    public async Task TeacherSavesAndEdits_RealCookiesAndSql_StudentHistoryAndScheduleStayConsistent()
    {
        var data = await SeedAsync();
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture, new ObserverTimeProvider(Now));
        using var teacher = host.CreateClient();
        using var student = host.CreateClient();
        using var secondStudent = host.CreateClient();
        await LoginAsync(teacher, data.TeacherEmail);
        await LoginAsync(student, data.Data.StudentEmail);
        await LoginAsync(secondStudent, data.Data.OtherStudentEmail);

        var before = await student.GetStringAsync("/Student/Attendance");
        Assert.Equal(0, HistoryTotal(before));
        var scheduleBefore = await student.GetStringAsync("/Student/Schedule?week=2026-12-05");
        Assert.Contains("timetable-card card-status-T", scheduleBefore);
        Assert.DoesNotContain("timetable-card card-status-P", scheduleBefore);

        var fields = await AttendanceFormAsync(teacher, data.Data.Class);
        fields["TeacherId"] = data.Data.Class.OtherTeacherId.ToString();
        fields["actorUserId"] = data.Data.Class.OtherTeacherId.ToString();
        fields["Students[0].FullName"] = "FORGED STUDENT NAME";
        var saved = await teacher.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var reopened = await teacher.GetStringAsync(saved.Headers.Location!);
        Assert.Contains("Đã lưu điểm danh.", WebUtility.HtmlDecode(reopened));
        Assert.DoesNotContain("FORGED STUDENT NAME", reopened);
        await using (var db = _fixture.CreateContext())
        {
            var rows = await db.Attendances.Where(item => item.ClassSessionId == data.Data.Class.SessionId)
                .OrderBy(item => item.UserId).ToListAsync();
            Assert.Equal(new[] { "P", "L", "A" }, rows.Select(item => item.Status));
            Assert.Equal("Có mặt đầy đủ ✓", rows[0].Note);
        }

        var history = await student.GetStringAsync($"/Student/Attendance?classId={data.Data.Class.ClassId}");
        Assert.Equal(1, HistoryTotal(history));
        Assert.Contains("data-history-present=\"1\"", history);
        Assert.Contains("Có mặt đầy đủ ✓", WebUtility.HtmlDecode(history));
        Assert.DoesNotContain("Ghi chú riêng sinh viên thứ hai", WebUtility.HtmlDecode(history));
        var schedule = await student.GetStringAsync("/Student/Schedule?week=2026-12-05");
        Assert.Contains("timetable-card card-status-P", schedule);
        Assert.Contains("P201", schedule);
        Assert.Contains("09:25", schedule);
        var otherHistory = await secondStudent.GetStringAsync("/Student/Attendance");
        Assert.Contains("data-history-late>1</strong>", otherHistory);
        Assert.DoesNotContain("Có mặt đầy đủ ✓", WebUtility.HtmlDecode(otherHistory));
        Assert.Contains("timetable-card card-status-L", await secondStudent.GetStringAsync("/Student/Schedule?week=2026-12-05"));

        fields = await AttendanceFormAsync(teacher, data.Data.Class);
        fields["Students[0].Status"] = "A";
        fields["Students[0].Note"] = "Xin phép vắng — đã cập nhật";
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields))).StatusCode);
        var edited = await student.GetStringAsync("/Student/Attendance");
        Assert.Contains("data-history-present=\"0\"", edited);
        Assert.Contains("data-history-absent>1</strong>", edited);
        Assert.Contains("Xin phép vắng — đã cập nhật", WebUtility.HtmlDecode(edited));
        Assert.Contains("timetable-card card-status-A", await student.GetStringAsync("/Student/Schedule?week=2026-12-05"));

        fields = await AttendanceFormAsync(teacher, data.Data.Class);
        fields["Students[0].Status"] = "A";
        fields["Students[0].Note"] = "";
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields))).StatusCode);
        await using (var db = _fixture.CreateContext())
        {
            var rows = await db.Attendances.Where(item => item.ClassSessionId == data.Data.Class.SessionId).ToListAsync();
            Assert.Equal(3, rows.Count);
            Assert.Null(rows.Single(item => item.UserId == data.Data.Class.StudentIds[0]).Note);
            Assert.Equal("A", rows.Single(item => item.UserId == data.Data.Class.StudentIds[0]).Status);
        }
        Assert.DoesNotContain("Xin phép vắng — đã cập nhật", WebUtility.HtmlDecode(await student.GetStringAsync("/Student/Attendance")));
    }

    [Theory]
    [InlineData("invalid-status", HttpStatusCode.BadRequest)]
    [InlineData("missing-student", HttpStatusCode.Conflict)]
    [InlineData("csrf", HttpStatusCode.BadRequest)]
    [InlineData("outsider", HttpStatusCode.Conflict)]
    [InlineData("duplicate-student", HttpStatusCode.BadRequest)]
    [InlineData("long-note", HttpStatusCode.BadRequest)]
    public async Task InvalidTeacherPost_NeverWritesPartialAttendance(string scenario, HttpStatusCode expected)
    {
        var data = await SeedAsync();
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var teacher = host.CreateClient();
        await LoginAsync(teacher, data.TeacherEmail);
        var fields = await AttendanceFormAsync(teacher, data.Data.Class);
        switch (scenario)
        {
            case "invalid-status": fields["Students[1].Status"] = "UNKNOWN"; break;
            case "missing-student":
                foreach (var key in fields.Keys.Where(key => key.StartsWith("Students[2]", StringComparison.Ordinal)).ToArray())
                    fields.Remove(key);
                break;
            case "csrf": fields.Remove("__RequestVerificationToken"); break;
            case "outsider": fields["Students[2].StudentId"] = int.MaxValue.ToString(); break;
            case "duplicate-student": fields["Students[2].StudentId"] = fields["Students[0].StudentId"]; break;
            case "long-note": fields["Students[2].Note"] = new string('x', 501); break;
        }
        var response = await teacher.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        Assert.Equal(expected, response.StatusCode);
        await using var db = _fixture.CreateContext();
        Assert.Empty(await db.Attendances.Where(item => item.ClassSessionId == data.Data.Class.SessionId).ToListAsync());
    }

    [Theory]
    [InlineData("student")]
    [InlineData("admin")]
    [InlineData("other-teacher")]
    public async Task OtherRolesAndOtherTeacher_CannotPostAttendanceWithValidCookieAndCsrf(string role)
    {
        var data = await SeedAsync();
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        var email = role == "student" ? data.Data.StudentEmail : role == "admin" ? data.AdminEmail : data.OtherTeacherEmail;
        await LoginAsync(client, email);
        var dashboard = await client.GetStringAsync("/Dashboard");
        var fields = AttendanceFields(data.Data.Class, Token(dashboard));
        var response = await client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Login/Denied", response.Headers.Location!.OriginalString);
        await using var db = _fixture.CreateContext();
        Assert.Empty(await db.Attendances.Where(item => item.ClassSessionId == data.Data.Class.SessionId).ToListAsync());
    }

    [Fact]
    public async Task TeacherRoleChangedInSql_StaleTeacherCookieCannotSave()
    {
        var data = await SeedAsync();
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var teacher = host.CreateClient();
        await LoginAsync(teacher, data.TeacherEmail);
        var fields = await AttendanceFormAsync(teacher, data.Data.Class);
        await using (var db = _fixture.CreateContext())
        {
            (await db.Users.FindAsync(data.Data.Class.TeacherId))!.Role = Roles.Student;
            await db.SaveChangesAsync();
        }
        var response = await teacher.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Login/Denied", response.Headers.Location!.OriginalString);
        await using var read = _fixture.CreateContext();
        Assert.Empty(await read.Attendances.Where(item => item.ClassSessionId == data.Data.Class.SessionId).ToListAsync());
    }

    [Fact]
    public async Task Schedule_AllSixSlots_SundayAndNextMonday_UsesOnlyOwnSqlSessions()
    {
        var data = await SeedAsync();
        var starts = new[] { new TimeOnly(7, 15), new TimeOnly(9, 25), new TimeOnly(12, 0), new TimeOnly(14, 10), new TimeOnly(16, 20), new TimeOnly(18, 30) };
        await using (var db = _fixture.CreateContext())
        {
            for (var slot = 1; slot <= 6; slot++)
            {
                if (slot == 2) continue;
                db.ClassSessions.Add(new ClassSession { ClassId = data.Data.Class.ClassId, Date = new DateTime(2026, 12, 5), SlotNumber = slot, StartTime = starts[slot - 1], EndTime = starts[slot - 1].AddHours(2), Room = $"P{200 + slot}" });
            }
            db.ClassSessions.AddRange(
                new ClassSession { ClassId = data.Data.Class.ClassId, Date = new DateTime(2026, 12, 6), SlotNumber = 2, StartTime = starts[1], EndTime = starts[1].AddHours(2), Room = "P207" },
                new ClassSession { ClassId = data.Data.Class.ClassId, Date = new DateTime(2026, 12, 7), SlotNumber = 1, StartTime = starts[0], EndTime = starts[0].AddHours(2), Room = "P208" });
            await db.SaveChangesAsync();
        }
        // UTC còn 04/12 nhưng Việt Nam đã sang 05/12; không phụ thuộc timezone máy chạy test.
        var clock = new ObserverTimeProvider(new DateTimeOffset(2026, 12, 4, 18, 0, 0, TimeSpan.Zero));
        await using var read = _fixture.CreateContext();
        var service = new StudentLearningService(new StudentLearningRepository(read), clock, NullLogger<StudentLearningService>.Instance);
        var current = (await service.ScheduleAsync(data.Data.Class.StudentIds[0], null)).Data!;
        Assert.Equal(new DateOnly(2026, 12, 5), current.Today);
        Assert.Equal(new DateOnly(2026, 11, 30), current.Week);
        Assert.Equal(7, current.Rows.Count);
        Assert.Equal(Enumerable.Range(1, 6), current.Rows.Select(item => item.SlotNumber!.Value).Distinct().Order());
        Assert.All(current.Rows, item => Assert.Equal(data.Data.Class.ClassId, item.ClassId));
        Assert.Equal(7, (await service.ScheduleAsync(data.Data.Class.StudentIds[0], new DateOnly(2026, 12, 6))).Data!.Rows.Count);
        var next = (await service.ScheduleAsync(data.Data.Class.StudentIds[0], new DateOnly(2026, 12, 7))).Data!;
        Assert.Equal(new DateOnly(2026, 12, 7), Assert.Single(next.Rows).Day);
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture, clock);
        using var student = host.CreateClient();
        await LoginAsync(student, data.Data.StudentEmail);
        var html = await student.GetStringAsync("/Student/Schedule");
        Assert.Equal(7, Regex.Matches(html, "class=\"timetable-card ").Count);
        Assert.Contains("P207", html);
        Assert.DoesNotContain("P208", html);
    }

    private static Dictionary<string, string> AttendanceFields(AttendanceSqlScenario data, string token)
    {
        var fields = new Dictionary<string, string>
        {
            ["ClassRoomId"] = data.ClassId.ToString(),
            ["ClassSessionId"] = data.SessionId.ToString(),
            ["__RequestVerificationToken"] = token
        };
        var statuses = new[] { "P", "L", "A" };
        var notes = new[] { "Có mặt đầy đủ ✓", "Ghi chú riêng sinh viên thứ hai", "Vắng có thông báo" };
        for (var index = 0; index < data.StudentIds.Length; index++)
        {
            fields[$"Students[{index}].StudentId"] = data.StudentIds[index].ToString();
            fields[$"Students[{index}].Status"] = statuses[index];
            fields[$"Students[{index}].Note"] = notes[index];
        }
        return fields;
    }

    private static async Task<Dictionary<string, string>> AttendanceFormAsync(HttpClient teacher, AttendanceSqlScenario data)
        => AttendanceFields(data, Token(await teacher.GetStringAsync($"/Attendance?classRoomId={data.ClassId}&classSessionId={data.SessionId}")));

    private static int HistoryTotal(string html) => int.Parse(Regex.Match(html, "data-history-total>(\\d+)</strong>").Groups[1].Value);
    private static string Token(string html)
    {
        var value = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(value);
        return WebUtility.HtmlDecode(value);
    }
    private static async Task LoginAsync(HttpClient client, string email)
    {
        var page = await client.GetStringAsync("/Login");
        var response = await client.PostAsync("/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["Login.Email"] = email, ["Login.Password"] = "test-password-123", ["__RequestVerificationToken"] = Token(page) }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }
    private sealed record FlowData(NotificationScenario Data, string TeacherEmail, string OtherTeacherEmail, string AdminEmail);
}
