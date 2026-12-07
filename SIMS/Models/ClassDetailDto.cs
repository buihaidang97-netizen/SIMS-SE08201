namespace SIMS.Models;

// Trang chi tiết lớp: thông tin, sinh viên đang học và các buổi học.
public sealed record ClassDetailDto(
    int ClassId,
    string Code,
    string? Name,
    string MajorName,
    string SubjectCode,
    string SubjectName,
    string? TeacherName,
    int Capacity,
    string? Semester,
    int Status,
    DateTime? StartDate,
    DateTime? EndDate,
    int TotalSessions,
    IReadOnlyList<ClassStudentDto> Students,
    IReadOnlyList<ClassSessionDto> Sessions,
    string? MajorCode = null);
