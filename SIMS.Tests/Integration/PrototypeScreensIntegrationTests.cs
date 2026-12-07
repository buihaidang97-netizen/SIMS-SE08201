using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SIMS.Models;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;
using SIMS.Tests.Fakes.Observer;

namespace SIMS.Tests.Integration;

[Trait("Category", "SqlServer")]
public sealed partial class PrototypeScreensIntegrationTests : IAsyncLifetime
{
    private readonly AttendanceSqlServerFixture _fixture = new();
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 2, 30, 0, TimeSpan.Zero);
    public Task InitializeAsync() => _fixture.InitializeAsync();
    public Task DisposeAsync() => _fixture.DisposeAsync();
    private static AnnouncementService Announcements(SimsDbContext db) => new(new AnnouncementRepository(db), new ObserverTimeProvider(Now), NullLogger<AnnouncementService>.Instance);
    private static StudentLearningService Learning(SimsDbContext db) => new(new StudentLearningRepository(db), new ObserverTimeProvider(Now), NullLogger<StudentLearningService>.Instance);
    private static AnnouncementFormViewModel Form(int classId) => new() { Title = "Thông báo lớp <script>alert(1)</script>", Body = "Nội dung dòng 1\nDòng 2 <img src=x onerror=alert(1)>", Audience = "Class", TargetId = classId };

    private async Task<ScreenData> SeedAsync()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        var session = (await db.ClassSessions.FindAsync(data.Class.SessionId))!;
        session.Date = new DateTime(2026, 12, 5); session.SlotNumber = 2; session.StartTime = new(9, 25); session.EndTime = new(11, 25); session.Room = "P201";
        var teacher = (await db.Users.FindAsync(data.Class.TeacherId))!;
        var other = (await db.Users.FindAsync(data.Class.OtherTeacherId))!;
        var password = (await db.Users.FindAsync(data.Class.StudentIds[0]))!.HashPassword;
        teacher.HashPassword = password; other.HashPassword = password;
        var admin = new User { Email = $"admin-{Guid.NewGuid():N}@test.invalid", Role = Roles.Admin, FullName = "Admin test", HashPassword = password };
        db.Users.Add(admin);
        db.Attendances.AddRange(data.Class.StudentIds.Select((id, index) => new Attendance { UserId = id, ClassSessionId = session.SessionId, Status = new[] { "P", "L", "A" }[index], Note = index == 0 ? "Ghi chú riêng <script>secret</script>" : "Không được đọc ghi chú này" }));
        await db.SaveChangesAsync();
        return new(data, admin.UserId, admin.Email, teacher.Email, other.Email);
    }

    [Fact]
    public async Task StudentHistory_OnlyOwnMarks_AndFiltersOwnClassDateAndNote()
    {
        var data = await SeedAsync(); await using var db = _fixture.CreateContext();
        var own = await Learning(db).HistoryAsync(data.Data.Class.StudentIds[0], null, "riêng");
        Assert.True(own.Succeeded); Assert.Equal(1, own.Data!.Present); Assert.Equal(0, own.Data.Late);
        Assert.Equal("P201", Assert.Single(own.Data.Rows).Room);
        Assert.Empty((await Learning(db).HistoryAsync(data.Data.Class.StudentIds[0], null, "Không được đọc")).Data!.Rows);
        Assert.Single((await Learning(db).HistoryAsync(data.Data.Class.StudentIds[0], data.Data.Class.ClassId, "05/12/2026")).Data!.Rows);
        Assert.Equal(AttendanceResultCode.NotFound, (await Learning(db).HistoryAsync(data.Data.Class.StudentIds[0], int.MaxValue, null)).Code);
        Assert.Equal(AttendanceResultCode.InvalidRequest, (await Learning(db).HistoryAsync(data.Data.Class.StudentIds[0], null, new string('x', 101))).Code);
    }

    [Theory]
    [InlineData("Withdrawn")]
    [InlineData("active")]
    [InlineData("Active ")]
    public async Task IneligibleEnrollment_PreservesOwnHistory_ButNotCurrentSchedule(string status)
    {
        var data = await SeedAsync(); await using var db = _fixture.CreateContext();
        (await db.Enrollments.SingleAsync(item => item.ClassId == data.Data.Class.ClassId && item.UserId == data.Data.Class.StudentIds[0])).Status = status;
        await db.SaveChangesAsync();
        Assert.Single((await Learning(db).HistoryAsync(data.Data.Class.StudentIds[0], null, null)).Data!.Rows);
        Assert.Empty((await Learning(db).ScheduleAsync(data.Data.Class.StudentIds[0], new DateOnly(2026, 12, 5))).Data!.Rows);
    }

    [Theory]
    [InlineData("TEACHER")]
    [InlineData("ADMIN")]
    [InlineData("STUDENT ")]
    public async Task ChangedStudentRole_IsRejectedByBothReadServices(string role)
    {
        var data = await SeedAsync(); await using var db = _fixture.CreateContext();
        (await db.Users.FindAsync(data.Data.Class.StudentIds[0]))!.Role = role; await db.SaveChangesAsync();
        Assert.Equal(AttendanceResultCode.Forbidden, (await Learning(db).HistoryAsync(data.Data.Class.StudentIds[0], null, null)).Code);
        Assert.Equal(AttendanceResultCode.Forbidden, (await Learning(db).ScheduleAsync(data.Data.Class.StudentIds[0], null)).Code);
    }

    [Fact]
    public async Task Schedule_NormalizesMonday_UsesVietnamDateAndOnlyOwnClasses()
    {
        var data = await SeedAsync(); await _fixture.SeedAsync(); await using var db = _fixture.CreateContext();
        var result = await Learning(db).ScheduleAsync(data.Data.Class.StudentIds[0], null);
        Assert.True(result.Succeeded); Assert.Equal(new DateOnly(2026, 11, 30), result.Data!.Week);
        Assert.Equal(new DateOnly(2026, 12, 5), result.Data.Today);
        Assert.Equal(2, Assert.Single(result.Data.Rows).SlotNumber);
        Assert.Empty((await Learning(db).ScheduleAsync(data.Data.Class.StudentIds[0], new DateOnly(2027, 1, 1))).Data!.Rows);
        Assert.Equal(AttendanceResultCode.InvalidRequest, (await Learning(db).ScheduleAsync(data.Data.Class.StudentIds[0], DateOnly.MaxValue)).Code);
    }

    [Fact]
    public async Task TeacherSend_SnapshotsEligibleRecipients_AndReplayPreservesReadState()
    {
        var data = await SeedAsync(); await using var db = _fixture.CreateContext(); var form = Form(data.Data.Class.ClassId);
        (await db.Enrollments.SingleAsync(item => item.UserId == data.Data.Class.StudentIds[2])).Status = "Withdrawn"; await db.SaveChangesAsync();
        var sent = await Announcements(db).SendAsync(data.Data.Class.TeacherId, false, form); Assert.True(sent.Succeeded); Assert.Equal(2, sent.Data);
        Assert.True((await NotificationTestData.Service(db, new ObserverTimeProvider(Now)).MarkAnnouncementReadAsync(data.Data.Class.StudentIds[0], form.RequestId)).Succeeded);
        await using var retry = _fixture.CreateContext();
        Assert.True((await Announcements(retry).SendAsync(data.Data.Class.TeacherId, false, form)).Succeeded);
        Assert.Single(await retry.Announcements.ToListAsync()); Assert.Equal(2, await retry.AnnouncementRecipients.CountAsync());
        Assert.Equal(Now, (await retry.AnnouncementRecipients.SingleAsync(item => item.StudentId == data.Data.Class.StudentIds[0])).ReadAt);
        form.Body = "Khác nội dung cũ"; Assert.False((await Announcements(retry).SendAsync(data.Data.Class.TeacherId, false, form)).Succeeded);
        Assert.False((await NotificationTestData.Service(retry).MarkAnnouncementReadAsync(data.Data.Class.StudentIds[2], form.RequestId)).Succeeded);
    }

    [Theory]
    [InlineData("other-teacher")]
    [InlineData("student")]
    [InlineData("school")]
    [InlineData("blank")]
    [InlineData("unknown-audience")]
    public async Task InvalidOrUnauthorizedSend_DoesNotCreateMessages(string scenario)
    {
        var data = await SeedAsync(); await using var db = _fixture.CreateContext(); var form = Form(data.Data.Class.ClassId);
        var actor = scenario == "other-teacher" ? data.Data.Class.OtherTeacherId : scenario == "student" ? data.Data.Class.StudentIds[0] : data.Data.Class.TeacherId;
        if (scenario == "school") { form.Audience = "School"; form.TargetId = null; }
        if (scenario == "blank") form.Body = " ";
        if (scenario == "unknown-audience") form.Audience = "Everyone";
        Assert.False((await Announcements(db).SendAsync(actor, false, form)).Succeeded);
        Assert.Empty(await db.Announcements.ToListAsync()); Assert.Empty(await db.AnnouncementRecipients.ToListAsync());
    }

    [Theory]
    [InlineData("School", 3)]
    [InlineData("Class", 3)]
    [InlineData("Major", 1)]
    public async Task AdminScopes_ResolveRecipientsOnServer(string audience, int count)
    {
        var data = await SeedAsync(); await using var db = _fixture.CreateContext(); var form = Form(data.Data.Class.ClassId); form.Audience = audience;
        if (audience == "School") form.TargetId = null;
        if (audience == "Major")
        {
            var major = await db.Majors.SingleAsync(); (await db.Users.FindAsync(data.Data.Class.StudentIds[0]))!.MajorId = major.MajorId;
            await db.SaveChangesAsync(); form.TargetId = major.MajorId;
        }
        var sent = await Announcements(db).SendAsync(data.AdminId, true, form);
        Assert.True(sent.Succeeded); Assert.Equal(count, sent.Data);
        Assert.DoesNotContain(await db.AnnouncementRecipients.ToListAsync(), item => item.StudentId == data.AdminId);
    }

    [Fact]
    public async Task ConcurrentRepeatedSend_IsAtomicAndDoesNotDuplicate()
    {
        var data = await SeedAsync(); var form = Form(data.Data.Class.ClassId);
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ => { await using var db = _fixture.CreateContext(); return await Announcements(db).SendAsync(data.Data.Class.TeacherId, false, form); }));
        Assert.All(results, item => Assert.True(item.Succeeded)); Assert.Equal(3, results.Sum(item => item.Data));
        await using var read = _fixture.CreateContext(); Assert.Single(await read.Announcements.ToListAsync()); Assert.Equal(3, await read.AnnouncementRecipients.CountAsync());
    }

    [Fact]
    public async Task DeliveryFailure_RollsBackParentAndRecipients_ThenCanRetry()
    {
        var data = await SeedAsync(); var form = Form(data.Data.Class.ClassId); await using var db = _fixture.CreateContext();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE dbo.announcement_recipients ADD CONSTRAINT CK_test_manual_failure CHECK (StudentId=-1);");
        Assert.Equal(NotificationResultCode.Unavailable, (await Announcements(db).SendAsync(data.Data.Class.TeacherId, false, form)).Code);
        Assert.Empty(await db.Announcements.ToListAsync()); Assert.Empty(await db.AnnouncementRecipients.ToListAsync());
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE dbo.announcement_recipients DROP CONSTRAINT CK_test_manual_failure;");
        Assert.True((await Announcements(db).SendAsync(data.Data.Class.TeacherId, false, form)).Succeeded);
    }

    [Fact]
    public async Task AdminDelete_HidesOnlyOwnAnnouncement_AndRetainsReadHistoryAndAutomaticNotifications()
    {
        var data = await SeedAsync(); await using var db = _fixture.CreateContext(); var form = Form(data.Data.Class.ClassId);
        Assert.True((await Announcements(db).SendAsync(data.AdminId, true, form)).Succeeded);
        await NotificationTestData.Sink(db).DeliverAsync(data.Data.Message());
        await NotificationTestData.Service(db, new ObserverTimeProvider(Now)).MarkAnnouncementReadAsync(data.Data.Class.StudentIds[0], form.RequestId);
        Assert.False((await Announcements(db).DeleteAsync(data.Data.Class.TeacherId, form.RequestId)).Succeeded);
        var another = new User { Email = $"{Guid.NewGuid():N}@test.invalid", Role = Roles.Admin, FullName = "Other admin" }; db.Users.Add(another); await db.SaveChangesAsync();
        Assert.False((await Announcements(db).DeleteAsync(another.UserId, form.RequestId)).Succeeded);
        Assert.True((await Announcements(db).DeleteAsync(data.AdminId, form.RequestId)).Succeeded);
        Assert.True((await Announcements(db).DeleteAsync(data.AdminId, form.RequestId)).Succeeded);
        var inbox = (await NotificationTestData.Service(db).GetInboxAsync(data.Data.Class.StudentIds[0], false, 1)).Data!;
        Assert.Equal(1, inbox.TotalCount); Assert.Null(Assert.Single(inbox.Items).AnnouncementId);
        Assert.Equal(Now, (await db.AnnouncementRecipients.AsNoTracking().SingleAsync(item => item.StudentId == data.Data.Class.StudentIds[0])).ReadAt);
    }

    [Fact]
    public async Task CombinedInbox_PaginatesBothKinds_AndMarkAllReadIsOwnedAndRepeatable()
    {
        var data = await SeedAsync(); await using var db = _fixture.CreateContext();
        for (var index = 0; index < 25; index++)
        {
            var id = Guid.NewGuid(); db.Announcements.Add(new() { AnnouncementId = id, SenderId = data.AdminId, SenderName = "Admin", Title = $"Thông báo {index}", Body = "Nội dung", Audience = "School", AudienceLabel = "Toàn trường", CreatedAt = Now.AddMinutes(index) });
            db.AnnouncementRecipients.Add(new() { AnnouncementId = id, StudentId = data.Data.Class.StudentIds[0] });
        }
        await db.SaveChangesAsync(); await NotificationTestData.Sink(db).DeliverAsync(data.Data.Message());
        var service = NotificationTestData.Service(db); var first = (await service.GetInboxAsync(data.Data.Class.StudentIds[0], false, 1)).Data!;
        var second = (await service.GetInboxAsync(data.Data.Class.StudentIds[0], false, 2)).Data!;
        Assert.Equal(26, first.TotalCount); Assert.Equal(20, first.Items.Count); Assert.Equal(6, second.Items.Count);
        Assert.Equal(26, (await service.MarkAllReadAsync(data.Data.Class.StudentIds[0])).Data);
        Assert.Equal(0, (await service.MarkAllReadAsync(data.Data.Class.StudentIds[0])).Data);
        Assert.Equal(0, (await service.GetInboxAsync(data.Data.Class.StudentIds[0], true, 1)).Data!.UnreadCount);
        Assert.Equal(0, (await service.GetInboxAsync(data.Data.Class.StudentIds[1], false, 1)).Data!.TotalCount);
    }

    [Fact]
    public async Task TeacherToStudentHttpFlow_ValidatesCsrfAndRendersAllPrototypeScreens()
    {
        var data = await SeedAsync();
        await using (var db = _fixture.CreateContext())
        {
            db.ClassSessions.AddRange(
                new ClassSession { ClassId = data.Data.Class.ClassId, Date = new DateTime(2026, 12, 6), SlotNumber = 1, StartTime = new(7, 15), EndTime = new(9, 15), Room = "P301" },
                new ClassSession { ClassId = data.Data.Class.ClassId, Date = new DateTime(2026, 12, 5), SlotNumber = 3, StartTime = new(12, 0), EndTime = new(14, 0), Room = "P401" });
            await db.SaveChangesAsync();
        }
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture, new ObserverTimeProvider(Now));
        using var teacher = host.CreateClient(); await LoginAsync(teacher, data.TeacherEmail);
        var compose = await teacher.GetStringAsync("/Teacher/Notifications"); Snapshot("teacher-notifications-empty.html", compose);
        var id = TokenValue(compose, "Form.RequestId"); Assert.NotEmpty(id);
        var fields = new Dictionary<string, string> { ["Form.RequestId"] = id, ["Form.Title"] = "Thông báo <script>unsafe</script>", ["Form.Body"] = "Nội dung <img src=x onerror=alert(1)>", ["Form.Audience"] = "Class", ["Form.TargetId"] = data.Data.Class.ClassId.ToString() };
        Assert.Equal(HttpStatusCode.BadRequest, (await teacher.PostAsync("/Teacher/Notifications/Send", new FormUrlEncodedContent(fields))).StatusCode);
        fields["__RequestVerificationToken"] = TokenValue(compose, "__RequestVerificationToken");
        Assert.Equal(HttpStatusCode.Redirect, (await teacher.PostAsync("/Teacher/Notifications/Send", new FormUrlEncodedContent(fields))).StatusCode);
        var sent = await teacher.GetStringAsync("/Teacher/Notifications"); Snapshot("teacher-notifications.html", sent); Assert.Contains("3 người nhận", WebUtility.HtmlDecode(sent));
        Snapshot("teacher-attendance.html", await teacher.GetStringAsync("/Attendance"));
        var sheet = await teacher.GetStringAsync($"/Attendance?classRoomId={data.Data.Class.ClassId}&classSessionId={data.Data.Class.SessionId}");
        Snapshot("teacher-attendance-sheet.html", sheet); Assert.Contains("P201", sheet); Assert.Contains("09:25", sheet);
        using var student = host.CreateClient(); await LoginAsync(student, data.Data.StudentEmail);
        var history = await student.GetStringAsync("/Student/Attendance"); Snapshot("student-attendance.html", history);
        Assert.Contains("Ghi chú riêng", WebUtility.HtmlDecode(history)); Assert.DoesNotContain("<script>secret</script>", history);
        var schedule = await student.GetStringAsync("/Student/Schedule?week=2026-12-05"); Snapshot("student-schedule.html", schedule); Assert.Contains("P201", schedule);
        Assert.Contains("Sắp diễn ra", WebUtility.HtmlDecode(schedule));
        var todayCard = Regex.Match(WebUtility.HtmlDecode(schedule), "<a[^>]*card-status-T[^>]*>.*?</a>", RegexOptions.Singleline).Value;
        Assert.NotEmpty(todayCard);
        Assert.Contains("Hôm nay", todayCard);
        Assert.Contains("Chờ ĐD", todayCard);
        var inbox = await student.GetStringAsync("/Notifications"); Snapshot("student-notifications.html", inbox);
        Assert.Contains("Nội dung", WebUtility.HtmlDecode(inbox)); Assert.DoesNotContain("<img src=x onerror=alert(1)>", inbox);
        var read = await student.PostAsync("/Notifications/MarkAnnouncementRead", new FormUrlEncodedContent(new Dictionary<string, string> { ["announcementId"] = id, ["__RequestVerificationToken"] = TokenValue(inbox, "__RequestVerificationToken") }));
        Assert.Equal(HttpStatusCode.Redirect, read.StatusCode);
        Assert.Contains("data-unread-count>0", await student.GetStringAsync("/Notifications"));
        using var admin = host.CreateClient(); await LoginAsync(admin, data.AdminEmail);
        var adminCompose = await admin.GetStringAsync("/Admin/Notifications"); Snapshot("admin-notifications-empty.html", adminCompose);
        Assert.DoesNotContain("href=\"/Modules/Attendance\"", adminCompose);
        var adminFields = new Dictionary<string, string> { ["Form.RequestId"] = TokenValue(adminCompose, "Form.RequestId"), ["Form.Title"] = "Thông báo toàn trường", ["Form.Body"] = "Lịch nghỉ học", ["Form.Audience"] = "School", ["__RequestVerificationToken"] = TokenValue(adminCompose, "__RequestVerificationToken") };
        Assert.Equal(HttpStatusCode.Redirect, (await admin.PostAsync("/Admin/Notifications/Send", new FormUrlEncodedContent(adminFields))).StatusCode);
        var adminSent = await admin.GetStringAsync("/Admin/Notifications"); Snapshot("admin-notifications.html", adminSent);
        Assert.Contains("Thông báo toàn trường", WebUtility.HtmlDecode(adminSent));
        var deleted = await admin.PostAsync("/Admin/Notifications/Delete", new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = adminFields["Form.RequestId"], ["__RequestVerificationToken"] = TokenValue(adminSent, "__RequestVerificationToken") }));
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.DoesNotContain("Thông báo toàn trường", WebUtility.HtmlDecode(await student.GetStringAsync("/Notifications")));
    }

    [Theory]
    [InlineData("student", "/Teacher/Notifications")]
    [InlineData("student", "/Admin/Notifications")]
    [InlineData("teacher", "/Student/Attendance")]
    [InlineData("teacher", "/Student/Schedule")]
    [InlineData("teacher", "/Admin/Notifications")]
    [InlineData("admin", "/Teacher/Notifications")]
    public async Task HttpRoutes_RejectOtherRoles(string role, string path)
    {
        var data = await SeedAsync(); await using var host = await NotificationsHttpTestHost.StartAsync(_fixture); using var client = host.CreateClient();
        await LoginAsync(client, role == "student" ? data.Data.StudentEmail : role == "teacher" ? data.TeacherEmail : data.AdminEmail);
        var response = await client.GetAsync(path); Assert.Equal(HttpStatusCode.Redirect, response.StatusCode); Assert.Contains("/Login/Denied", response.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("/Student/Attendance?classId=bad")]
    [InlineData("/Student/Attendance?classId=0")]
    [InlineData("/Student/Schedule?week=bad")]
    [InlineData("/Student/Schedule?week=9999-12-31")]
    public async Task InvalidStudentFilters_ReturnBadRequest(string path)
    {
        var data = await SeedAsync(); await using var host = await NotificationsHttpTestHost.StartAsync(_fixture); using var client = host.CreateClient();
        await LoginAsync(client, data.Data.StudentEmail); Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task UpgradeScript_FromOldSchema_IsRepeatableAndPreservesBusinessData()
    {
        var data = await SeedAsync(); await using var db = _fixture.CreateContext(); await NotificationTestData.Sink(db).DeliverAsync(data.Data.Message());
        var users = await db.Users.CountAsync(); var marks = await db.Attendances.CountAsync();
        await db.Database.ExecuteSqlRawAsync("DROP TABLE dbo.announcement_recipients; DROP TABLE dbo.announcements; ALTER TABLE dbo.class_sessions DROP CONSTRAINT CK_class_sessions_Schedule; ALTER TABLE dbo.class_sessions DROP COLUMN SlotNumber,StartTime,EndTime,Room;");
        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "UpgradeNgocPrototypeScreens.sql"));
        await db.Database.ExecuteSqlRawAsync(script); await db.Database.ExecuteSqlRawAsync(script);
        Assert.Equal(users, await db.Users.CountAsync()); Assert.Equal(marks, await db.Attendances.CountAsync()); Assert.Single(await db.StudentNotifications.ToListAsync());
        Assert.True((await Announcements(db).SendAsync(data.Data.Class.TeacherId, false, Form(data.Data.Class.ClassId))).Succeeded);
    }

    [Fact]
    public async Task HistoryHttp_TwoOwnClasses_FiltersRowsAndStatisticsTogether_AndCombinesSearch()
    {
        var data = await SeedAsync();
        int secondClassId;
        await using (var db = _fixture.CreateContext())
        {
            var firstClass = (await db.ClassRooms.FindAsync(data.Data.Class.ClassId))!;
            var secondClass = new ClassRoom
            {
                Code = $"SECOND-{Guid.NewGuid():N}",
                SubjectId = firstClass.SubjectId,
                TeacherId = firstClass.TeacherId,
                Capacity = 30
            };
            db.ClassRooms.Add(secondClass);
            await db.SaveChangesAsync();
            secondClassId = secondClass.ClassId;
            var session = new ClassSession { ClassId = secondClassId, Date = new DateTime(2026, 12, 12) };
            db.ClassSessions.Add(session);
            db.Enrollments.Add(new Enrollment { ClassId = secondClassId, UserId = data.Data.Class.StudentIds[0], Status = "Active" });
            await db.SaveChangesAsync();
            db.Attendances.Add(new Attendance { ClassSessionId = session.SessionId, UserId = data.Data.Class.StudentIds[0], Status = "A", Note = "Chỉ lớp thứ hai" });
            await db.SaveChangesAsync();
        }

        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.Data.StudentEmail);
        static int Total(string html) => int.Parse(Regex.Match(html, "data-history-total>(\\d+)</strong>").Groups[1].Value);
        static int[] Classes(string html) => Regex.Matches(html, "<tr data-history-class-id=\"(\\d+)\"")
            .Select(match => int.Parse(match.Groups[1].Value)).ToArray();

        var all = await client.GetStringAsync("/Student/Attendance");
        Assert.Equal(2, Total(all));
        Assert.Equal(new[] { data.Data.Class.ClassId, secondClassId }.Order(), Classes(all).Order());
        Assert.Contains("student-attendance.js", all);

        var first = await client.GetStringAsync($"/Student/Attendance?classId={data.Data.Class.ClassId}");
        Assert.Equal(1, Total(first));
        Assert.Equal(data.Data.Class.ClassId, Assert.Single(Classes(first)));
        Assert.Contains("data-history-present=\"1\"", first);
        Assert.Contains("data-history-absent>0</strong>", first);

        var second = await client.GetStringAsync($"/Student/Attendance?classId={secondClassId}");
        Assert.Equal(1, Total(second));
        Assert.Equal(secondClassId, Assert.Single(Classes(second)));
        Assert.Contains("data-history-present=\"0\"", second);
        Assert.Contains("data-history-absent>1</strong>", second);

        var excluded = await client.GetStringAsync($"/Student/Attendance?classId={data.Data.Class.ClassId}&search={Uri.EscapeDataString("Chỉ lớp thứ hai")}");
        Assert.Equal(0, Total(excluded));
        Assert.Empty(Classes(excluded));
        var included = await client.GetStringAsync($"/Student/Attendance?classId={secondClassId}&search={Uri.EscapeDataString("Chỉ lớp thứ hai")}");
        Assert.Equal(1, Total(included));
        Assert.Equal(secondClassId, Assert.Single(Classes(included)));
        Assert.Equal(2, Total(await client.GetStringAsync("/Student/Attendance?classId=&search=")));
    }

    private static string TokenValue(string html, string name) => WebUtility.HtmlDecode(Regex.Match(html, $"name=\"{Regex.Escape(name)}\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    private static async Task LoginAsync(HttpClient client, string email)
    {
        var html = await client.GetStringAsync("/Login");
        var response = await client.PostAsync("/Login", new FormUrlEncodedContent(new Dictionary<string, string> { ["Login.Email"] = email, ["Login.Password"] = "test-password-123", ["__RequestVerificationToken"] = TokenValue(html, "__RequestVerificationToken") }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }
    private static void Snapshot(string name, string html)
    {
        var directory = Environment.GetEnvironmentVariable("SIMS_PROTOTYPE_UI_SNAPSHOT"); if (string.IsNullOrEmpty(directory)) return;
        Directory.CreateDirectory(directory); File.WriteAllText(Path.Combine(directory, name), html.Replace("<head>", "<head><base href=\"http://localhost:5053/\">"));
    }
    private sealed record ScreenData(NotificationScenario Data, int AdminId, string AdminEmail, string TeacherEmail, string OtherTeacherEmail);
}
