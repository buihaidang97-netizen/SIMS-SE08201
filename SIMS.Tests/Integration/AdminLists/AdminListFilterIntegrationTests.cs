using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Integration.AdminLists;

/// <summary>
/// Tìm kiếm + bộ lọc nhanh 3 trang Admin và ô tìm "Xếp sinh viên vào lớp" trên SQL Server thật:
/// query string → binding → Service lọc → Razor render chip/bảng. Mỗi test tạo dữ liệu có mã riêng rồi tìm theo mã đó.
/// </summary>
[Trait("Category", "SqlServer")]
public sealed class AdminListFilterIntegrationTests : IClassFixture<HieuWebAppFactory>
{
    private readonly HieuWebAppFactory _factory;

    public AdminListFilterIntegrationTests(HieuWebAppFactory factory)
    {
        _factory = factory;
        _ = _factory.Services; // khởi động host để DB được tạo + seed trước khi test ghi dữ liệu
    }

    private static string Tag() => "F" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();

    private static string Results(string html) =>
        Regex.Match(html, "data-list-results.*?</table>", RegexOptions.Singleline).Value;

    private static string ChipCount(string html, string value) =>
        Regex.Match(html, $"data-list-chip=\"{value}\".*?data-list-count>([0-9]+)<", RegexOptions.Singleline).Groups[1].Value;

    [Fact]
    public async Task MajorPage_TitleSearchAndEmptyChip_CountsFromSql()
    {
        var tag = Tag();
        await using (var db = _factory.CreateDbContext())
        {
            var used = new Major { Code = tag + "A", Name = "Ngành có môn " + tag };
            var empty = new Major { Code = tag + "B", Name = "Ngành trống " + tag };
            db.Majors.AddRange(used, empty);
            await db.SaveChangesAsync();
            db.Subjects.Add(new Subject { Code = tag + "S", Name = "Môn " + tag, MajorId = used.MajorId, Credits = 3 });
            await db.SaveChangesAsync();
        }
        var admin = await HieuAdminClient.LoginAsync(_factory);

        var html = await admin.GetHtmlAsync($"/Major?q={tag}&filter=Empty");

        Assert.Contains("<title>Quản lý chuyên ngành", html);
        Assert.Contains(">Quản lý chuyên ngành</h2>", html);
        var table = Results(html);
        Assert.Contains($">{tag}B<", table);
        Assert.DoesNotContain($">{tag}A<", table);
        Assert.Equal(("2", "1", "1"), (ChipCount(html, ""), ChipCount(html, "NoSubjects"), ChipCount(html, "Empty")));
        Assert.Contains("aria-current=\"true\"", Regex.Match(html, "<a[^>]*data-list-chip=\"Empty\"[^>]*>").Value);
    }

    [Fact]
    public async Task SubjectPage_TeachingAndNoClassesChips_UseSqlClassCountsByDate()
    {
        var tag = Tag();
        int majorId;
        await using (var db = _factory.CreateDbContext())
        {
            var major = new Major { Code = tag + "M", Name = "Ngành " + tag };
            db.Majors.Add(major);
            await db.SaveChangesAsync();
            majorId = major.MajorId;
            var teaching = new Subject { Code = tag + "T", Name = "Đang dạy " + tag, MajorId = major.MajorId, Credits = 3 };
            var closedOnly = new Subject { Code = tag + "C", Name = "Lớp đã đóng " + tag, MajorId = major.MajorId, Credits = 3 };
            var none = new Subject { Code = tag + "N", Name = "Chưa mở " + tag, MajorId = major.MajorId, Credits = 2 };
            db.Subjects.AddRange(teaching, closedOnly, none);
            await db.SaveChangesAsync();
            var today = DateTime.Today;
            // Trạng thái lưu cố ý sai để chứng minh "Đang học" tính theo ngày.
            db.ClassRooms.AddRange(
                new ClassRoom { Code = tag + "1", SubjectId = teaching.SubjectId, MajorId = major.MajorId, Capacity = 30, Status = 0, StartDate = today.AddDays(-3), EndDate = today.AddDays(20) },
                new ClassRoom { Code = tag + "2", SubjectId = closedOnly.SubjectId, MajorId = major.MajorId, Capacity = 30, Status = 1, StartDate = today.AddDays(-60), EndDate = today.AddDays(-1) });
            await db.SaveChangesAsync();
        }
        var admin = await HieuAdminClient.LoginAsync(_factory);

        var teachingHtml = await admin.GetHtmlAsync($"/Subject?q={tag}&major={majorId}&filter=Teaching");
        var noClassHtml = await admin.GetHtmlAsync($"/Subject?q={tag}&credits=2&filter=NoClasses");

        Assert.Contains("<title>Quản lý môn học", teachingHtml);
        Assert.Matches($">{tag}T<", Results(teachingHtml));
        Assert.DoesNotMatch($">{tag}[CN]<", Results(teachingHtml));
        Assert.Equal(("3", "1", "1"), (ChipCount(teachingHtml, ""), ChipCount(teachingHtml, "NoClasses"), ChipCount(teachingHtml, "Teaching")));
        Assert.Matches($">{tag}N<", Results(noClassHtml));
        Assert.DoesNotMatch($">{tag}[TC]<", Results(noClassHtml));
        Assert.Contains($"<option value=\"{majorId}\" selected=\"selected\">", teachingHtml);
    }

    [Fact]
    public async Task ClassPage_FullNoTeacherChips_AndLegacyClassUsesSubjectMajor()
    {
        var tag = Tag();
        int subjectMajorId;
        await using (var db = _factory.CreateDbContext())
        {
            var subject = await db.Subjects.SingleAsync(s => s.Code == "SUB01");
            subjectMajorId = subject.MajorId;
            var teacher = await db.Users.SingleAsync(u => u.Email == HieuTeacherClassSeed.TeacherEmail);
            var student = new User { Email = $"{tag.ToLowerInvariant()}@sims.edu", FullName = "SV " + tag, StudentCode = tag, Role = Roles.Student,
                HashPassword = teacher.HashPassword, MajorId = subject.MajorId };
            db.Users.Add(student);
            var full = new ClassRoom { Code = tag + "FULL", SubjectId = subject.SubjectId, MajorId = subject.MajorId, TeacherId = teacher.UserId, Capacity = 1, Status = 1, Semester = "2099.1" };
            var legacy = new ClassRoom { Code = tag + "OLD", SubjectId = subject.SubjectId, MajorId = null, Capacity = 30, Status = 1, Semester = "2099.1" };
            db.ClassRooms.AddRange(full, legacy);
            await db.SaveChangesAsync();
            db.Enrollments.Add(new Enrollment { ClassId = full.ClassId, UserId = student.UserId, Status = "Active" });
            await db.SaveChangesAsync();
        }
        var admin = await HieuAdminClient.LoginAsync(_factory);

        var fullHtml = await admin.GetHtmlAsync($"/Class?q={tag}&filter=Full");
        var majorHtml = await admin.GetHtmlAsync($"/Class?q={tag}&major={subjectMajorId}&semester=2099.1&filter=NoTeacher");

        Assert.Contains("<title>Quản lý lớp học", fullHtml);
        Assert.Contains($">{tag}FULL<", Results(fullHtml));
        Assert.DoesNotContain($">{tag}OLD<", Results(fullHtml));
        Assert.Equal(("2", "1", "1"), (ChipCount(fullHtml, ""), ChipCount(fullHtml, "Full"), ChipCount(fullHtml, "NoTeacher")));
        Assert.Contains($">{tag}OLD<", Results(majorHtml));
        Assert.DoesNotContain($">{tag}FULL<", Results(majorHtml));
    }

    [Fact]
    public async Task EnrollPanel_SearchFiltersList_AndEnrollKeepsStudentsSelectedOutsideResults()
    {
        var tag = Tag();
        int classId, majorId;
        int[] ids;
        await using (var db = _factory.CreateDbContext())
        {
            var subject = await db.Subjects.SingleAsync(s => s.Code == "SUB01");
            majorId = subject.MajorId;
            var hash = (await db.Users.SingleAsync(u => u.Email == HieuAdminClient.AdminEmail)).HashPassword;
            var students = new[] { "An", "Bình" }.Select((name, i) => new User
            {
                Email = $"{tag.ToLowerInvariant()}{i}@sims.edu", FullName = $"{name} {tag}", StudentCode = $"{tag}{i}", Role = Roles.Student,
                HashPassword = hash, MajorId = subject.MajorId
            }).ToArray();
            db.Users.AddRange(students);
            var room = new ClassRoom { Code = tag + "EN", SubjectId = subject.SubjectId, MajorId = subject.MajorId, Capacity = 30, Status = 1,
                StartDate = DateTime.Today.AddDays(-1), EndDate = DateTime.Today.AddDays(30) };
            db.ClassRooms.Add(room);
            await db.SaveChangesAsync();
            classId = room.ClassId;
            ids = students.Select(s => s.UserId).ToArray();
        }
        var admin = await HieuAdminClient.LoginAsync(_factory);

        var html = await admin.GetHtmlAsync($"/Class/Details/{classId}?q={tag}0&major={majorId}");
        var list = Regex.Match(html, "data-enroll-list.*?</div>\\s*</div>", RegexOptions.Singleline).Value;
        Assert.Contains($"value=\"{ids[0]}\"", list);
        Assert.DoesNotContain($"value=\"{ids[1]}\"", list);
        Assert.Contains("data-enroll-kept", html);

        // Trình duyệt gửi SV đang hiện (ô tick) + SV đã chọn ở lần tìm trước (input ẩn) cùng tên userIds trong 1 lần POST.
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var response = await admin.Http.PostAsync("/Enrollment/Enroll", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token), new("classId", classId.ToString()), new("q", tag + "0"), new("major", majorId.ToString()),
            new("userIds", ids[0].ToString()), new("userIds", ids[1].ToString())
        ]));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains($"q={tag}0", response.Headers.Location!.OriginalString);

        await using var check = _factory.CreateDbContext();
        Assert.Equal(2, await check.Enrollments.CountAsync(e => e.ClassId == classId && ids.Contains(e.UserId) && e.Status == "Active"));
    }
}
