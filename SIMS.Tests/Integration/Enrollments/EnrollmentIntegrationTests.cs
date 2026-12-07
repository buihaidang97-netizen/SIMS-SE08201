using System.Net;
using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Integration.Enrollments;

/// <summary>
/// Điểm nối HTTP → EnrollmentController → EnrollmentService (+ rule) → EnrollmentRepository → SQL Server thật.
/// Mỗi test tự tạo lớp + SV với mã riêng để không phụ thuộc thứ tự chạy.
/// </summary>
[Trait("Category", "SqlServer")]
public sealed class EnrollmentIntegrationTests : IClassFixture<HieuWebAppFactory>
{
    private readonly HieuWebAppFactory _factory;

    public EnrollmentIntegrationTests(HieuWebAppFactory factory)
    {
        _factory = factory;
    }

    private static string Unique() => Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

    /// <summary>Lớp chưa mở (bắt đầu sau 30 ngày) thuộc ngành của SUB01, kèm SV cùng ngành và 1 SV khác ngành.</summary>
    private async Task<(ClassRoom Class, List<User> SameMajor, User OtherMajor)> SeedAsync(int sameMajorCount = 2, int capacity = 30)
    {
        await using var db = _factory.CreateDbContext();
        var subject = await db.Subjects.SingleAsync(s => s.Code == "SUB01");
        var otherMajor = await db.Majors.Where(m => m.MajorId != subject.MajorId).Select(m => m.MajorId).FirstAsync();
        var tag = Unique();

        var classRoom = new ClassRoom
        {
            Code = "IT" + tag, SubjectId = subject.SubjectId, MajorId = subject.MajorId, Capacity = capacity,
            StartDate = DateTime.Today.AddDays(30), EndDate = DateTime.Today.AddDays(120), TotalSessions = 0
        };
        User Student(int i, int majorId) => new()
        {
            StudentCode = $"I{tag}{i}", FullName = $"SV tích hợp {tag}-{i}", Email = $"it{tag.ToLowerInvariant()}{i}@sims.edu",
            HashPassword = "x", Role = Roles.Student, MajorId = majorId
        };
        var same = Enumerable.Range(1, sameMajorCount).Select(i => Student(i, subject.MajorId)).ToList();
        var other = Student(9, otherMajor);
        db.ClassRooms.Add(classRoom);
        db.Users.AddRange(same);
        db.Users.Add(other);
        await db.SaveChangesAsync();
        return (classRoom, same, other);
    }

    private static Dictionary<string, string> EnrollForm(int classId, params int[] userIds)
    {
        var form = new Dictionary<string, string> { ["classId"] = classId.ToString() };
        for (var i = 0; i < userIds.Length; i++)
            form[$"userIds[{i}]"] = userIds[i].ToString();
        return form;
    }

    [Fact]
    public async Task Enroll_SavesValidStudentsInSql_RejectsOtherMajor_AndDetailsShowsResult()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        var (cls, same, other) = await SeedAsync();
        var details = $"/Class/Details/{cls.ClassId}";

        var response = await admin.PostFormAsync(details, "/Enrollment/Enroll", EnrollForm(cls.ClassId, same[0].UserId, same[1].UserId, other.UserId));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using (var db = _factory.CreateDbContext())
        {
            var saved = await db.Enrollments.Where(e => e.ClassId == cls.ClassId).Select(e => e.UserId).OrderBy(id => id).ToListAsync();
            Assert.Equal(same.Select(s => s.UserId).OrderBy(id => id), saved);
        }
        var html = await admin.GetHtmlAsync(response.Headers.Location!.OriginalString);
        Assert.Contains("Đã xếp 2 sinh viên vào lớp.", html);
        Assert.Contains($"[{other.StudentCode}] {other.FullName}: khác ngành với lớp", html);
        Assert.Contains("Sinh viên trong lớp (2)", html);
        await using var check = _factory.CreateDbContext();
        var major = await check.Majors.SingleAsync(m => m.MajorId == cls.MajorId);
        Assert.Contains($"Ngành {major.Code} - {major.Name}", html);
    }

    [Fact]
    public async Task EnrollPanel_ListsOnlyAvailableStudentsOfClassMajor_FromSql()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        var (cls, same, other) = await SeedAsync();
        await admin.PostFormAsync($"/Class/Details/{cls.ClassId}", "/Enrollment/Enroll", EnrollForm(cls.ClassId, same[0].UserId));

        var html = await admin.GetHtmlAsync($"/Class/Details/{cls.ClassId}?q={same[1].StudentCode![..7]}");
        var all = await admin.GetHtmlAsync($"/Class/Details/{cls.ClassId}?q={other.StudentCode![..7]}&major=0");

        Assert.Contains($"value=\"{same[1].UserId}\"", html);
        Assert.DoesNotContain($"name=\"userIds\" value=\"{same[0].UserId}\"", html);
        Assert.DoesNotContain($"name=\"userIds\" value=\"{other.UserId}\"", html);
        Assert.Contains($"name=\"userIds\" value=\"{other.UserId}\"", all);
    }

    [Fact]
    public async Task Remove_BlockedWhenStudentHasAttendance_OtherwiseDeletesRow()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        var (cls, same, _) = await SeedAsync();
        await using (var db = _factory.CreateDbContext())
        {
            var session = new ClassSession { ClassId = cls.ClassId, Date = DateTime.Today.AddDays(30) };
            db.ClassSessions.Add(session);
            db.Enrollments.AddRange(same.Select(s => new Enrollment { UserId = s.UserId, ClassId = cls.ClassId }));
            await db.SaveChangesAsync();
            db.Attendances.Add(new Attendance { ClassSessionId = session.SessionId, UserId = same[0].UserId });
            await db.SaveChangesAsync();
        }
        var details = $"/Class/Details/{cls.ClassId}";

        await admin.PostFormAsync(details, "/Enrollment/Remove", new Dictionary<string, string> { ["classId"] = $"{cls.ClassId}", ["userId"] = $"{same[0].UserId}" });
        await admin.PostFormAsync(details, "/Enrollment/Remove", new Dictionary<string, string> { ["classId"] = $"{cls.ClassId}", ["userId"] = $"{same[1].UserId}" });

        await using var check = _factory.CreateDbContext();
        Assert.Equal([same[0].UserId], await check.Enrollments.Where(e => e.ClassId == cls.ClassId).Select(e => e.UserId).ToListAsync());
    }

    [Fact]
    public async Task Security_StudentIsDenied_AndPostWithoutAntiforgeryIsRejected()
    {
        var (cls, same, _) = await SeedAsync(sameMajorCount: 1);
        var student = await HieuAdminClient.LoginAsync(_factory, HieuAdminClient.StudentEmail);
        var studentToken = await HieuAdminClient.GetTokenAsync(student.Http, "/Dashboard");
        var form = EnrollForm(cls.ClassId, same[0].UserId);
        form["__RequestVerificationToken"] = studentToken;

        var studentResponse = await student.Http.PostAsync("/Enrollment/Enroll", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, studentResponse.StatusCode);
        Assert.Contains("/Login/Denied", studentResponse.Headers.Location?.OriginalString);

        var admin = await HieuAdminClient.LoginAsync(_factory);
        var noToken = await admin.Http.PostAsync("/Enrollment/Enroll", new FormUrlEncodedContent(EnrollForm(cls.ClassId, same[0].UserId)));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);

        await using var db = _factory.CreateDbContext();
        Assert.False(await db.Enrollments.AnyAsync(e => e.ClassId == cls.ClassId));
    }
}
