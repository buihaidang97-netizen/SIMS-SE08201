using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Helpers.Hieu;

/// <summary>
/// Dữ liệu riêng cho test Lớp phụ trách: 1 lớp do teacher@sims.edu dạy (môn SUB01), 3 buổi hôm qua / hôm nay /
/// tuần sau và 2 SV ghi danh Active. Mã lớp + email duy nhất để các test không phụ thuộc nhau.
/// <paramref name="startInDays"/> &gt; 1: dời cả lớp về tương lai (lớp chưa bắt đầu, mọi buổi đều chưa tới ngày).
/// </summary>
public sealed record HieuTeacherClassSeed(int ClassId, string ClassCode, int TeacherId, int PastSessionId, int TodaySessionId,
    int UpcomingSessionId, int StudentAId, int StudentBId)
{
    public const string TeacherEmail = "teacher@sims.edu";
    public const string OtherTeacherEmail = "teacher2@sims.edu";

    public static async Task<HieuTeacherClassSeed> CreateAsync(SimsDbContext db, int startInDays = 0)
    {
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var teacher = await db.Users.SingleAsync(u => u.Email == TeacherEmail);
        var subject = await db.Subjects.SingleAsync(s => s.Code == "SUB01");
        var today = DateTime.Today.AddDays(startInDays);

        var students = new[] { ("A", "Nguyễn Văn Điểm"), ("B", "Trần Thị Danh") }
            .Select(s => new User
            {
                Email = $"tc{suffix.ToLowerInvariant()}{s.Item1.ToLowerInvariant()}@sims.edu", FullName = s.Item2,
                StudentCode = $"TC{suffix}{s.Item1}", Role = Roles.Student, HashPassword = teacher.HashPassword, MajorId = subject.MajorId
            }).ToArray();
        db.Users.AddRange(students);

        var classRoom = new ClassRoom
        {
            Code = "TC" + suffix, Name = "Lớp phụ trách test", SubjectId = subject.SubjectId, MajorId = subject.MajorId, TeacherId = teacher.UserId,
            Capacity = 40, StartDate = today.AddDays(-1), EndDate = today.AddDays(7), TotalSessions = 3, Status = startInDays > 1 ? 0 : 1
        };
        db.ClassRooms.Add(classRoom);
        await db.SaveChangesAsync();

        var sessions = new[] { today.AddDays(-1), today, today.AddDays(7) }
            .Select(d => new ClassSession { ClassId = classRoom.ClassId, Date = d, Room = "P305" }).ToArray();
        db.ClassSessions.AddRange(sessions);
        db.Enrollments.AddRange(students.Select(s => new Enrollment { ClassId = classRoom.ClassId, UserId = s.UserId, Status = "Active" }));
        await db.SaveChangesAsync();

        return new HieuTeacherClassSeed(classRoom.ClassId, classRoom.Code, teacher.UserId,
            sessions[0].SessionId, sessions[1].SessionId, sessions[2].SessionId, students[0].UserId, students[1].UserId);
    }
}
