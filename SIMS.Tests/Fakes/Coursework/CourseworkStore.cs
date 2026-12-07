using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Fakes.Coursework;

/// <summary>Dữ liệu dùng chung cho các fake repository của module bài tập (thay database trong unit test).</summary>
public sealed class CourseworkStore
{
    public List<ClassRoom> Classes { get; } = [];
    public List<Subject> Subjects { get; } = [];
    public List<User> Users { get; } = [];
    public List<Enrollment> Enrollments { get; } = [];
    public List<Assignment> Assignments { get; } = [];
    public List<Question> Questions { get; } = [];
    public List<Submission> Submissions { get; } = [];
    public List<SubmissionDetail> Details { get; } = [];

    public int NextId { get; set; } = 100;

    public bool IsActiveStudent(int userId, int classId) =>
        Enrollments.Any(e => e.UserId == userId && e.ClassId == classId && e.Status == "Active")
        && Users.Any(u => u.UserId == userId && u.Role == Roles.Student);

    /// <summary>Lớp 1 (môn 1) do giảng viên 10 dạy; sinh viên 20 đang học, sinh viên 21 đã rút lớp.</summary>
    public static CourseworkStore Default()
    {
        var store = new CourseworkStore();
        store.Subjects.Add(new Subject { SubjectId = 1, Code = "PRO192", Name = "Lập trình hướng đối tượng", Credits = 3 });
        store.Classes.Add(new ClassRoom { ClassId = 1, Code = "CLS01", SubjectId = 1, TeacherId = 10 });
        store.Classes.Add(new ClassRoom { ClassId = 2, Code = "CLS02", SubjectId = 1, TeacherId = 11 });
        store.Users.Add(new User { UserId = 10, FullName = "Giảng viên A", Email = "gv@sims.edu", Role = Roles.Teacher });
        store.Users.Add(new User { UserId = 11, FullName = "Giảng viên B", Email = "gv2@sims.edu", Role = Roles.Teacher });
        store.Users.Add(new User { UserId = 20, FullName = "Sinh viên An", Email = "an@sims.edu", Role = Roles.Student, StudentCode = "BH00001" });
        store.Users.Add(new User { UserId = 21, FullName = "Sinh viên Bình", Email = "binh@sims.edu", Role = Roles.Student, StudentCode = "BH00002" });
        store.Enrollments.Add(new Enrollment { UserId = 20, ClassId = 1, Status = "Active" });
        store.Enrollments.Add(new Enrollment { UserId = 21, ClassId = 1, Status = "Dropped" });
        return store;
    }
}
