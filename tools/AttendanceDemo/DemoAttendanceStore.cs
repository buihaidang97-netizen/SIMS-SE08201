using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.AttendanceDemo;

public sealed class DemoAttendanceStore : IDisposable
{
    internal SemaphoreSlim Gate { get; } = new(1, 1);
    internal Dictionary<(int SessionId, int StudentId), string?> Notes { get; set; } = new();
    internal Dictionary<(int SessionId, int StudentId), string> Marks { get; set; } = new()
    {
        [(102, 21)] = "P", [(102, 22)] = "A", [(102, 23)] = "L"
    };
    internal IReadOnlyDictionary<int, string> UserRoles { get; } = new Dictionary<int, string>
    {
        [5] = Roles.Teacher, [6] = Roles.Teacher,
        [21] = Roles.Student, [22] = Roles.Student, [23] = Roles.Student
    };
    internal IReadOnlyList<AttendanceClassDto> Classes { get; } = new AttendanceClassDto[]
    {
        new(10, "APDP-SE08201", 5, "Applied Programming and Design Principles"),
        new(11, "OTHER-CLASS", 6, "Lớp của giảng viên khác"),
        new(12, "UIUX-SE08201", 5, "User Interface Design"),
        new(14, "SDLC-SE08201", 5, "Software Development Life Cycles")
    };
    internal IReadOnlyList<AttendanceSessionDto> Sessions { get; } = new AttendanceSessionDto[]
    {
        new(101, 10, new(2026, 12, 4), "Ca sáng · 08:00–10:00"),
        new(102, 10, new(2026, 12, 2), "Ca sáng · 08:00–10:00"),
        new(201, 11, new(2026, 12, 4), "Ca chiều"),
        new(1401, 14, new(2026, 12, 4), "Ca chiều · 13:00–15:00")
    };
    internal IReadOnlyList<AttendanceEnrollmentDto> Enrollments { get; } = new AttendanceEnrollmentDto[]
    {
        new(10, 21, "BH00021", "Nguyễn Minh An", Roles.Student, true),
        new(10, 22, "BH00022", "Trần Thanh Bình", Roles.Student, true),
        new(10, 23, null, "Lê Hải Châu", Roles.Student, true)
    };

    public void Dispose() => Gate.Dispose();
}
