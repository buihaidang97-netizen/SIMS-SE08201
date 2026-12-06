namespace SIMS.Models;

// Một dòng trong danh sách lớp, kèm sĩ số và tiến độ (buổi đã qua / tổng buổi).
public sealed record ClassListItemDto(
    int ClassId,
    string Code,
    string? Name,
    string MajorName,
    string SubjectCode,
    string SubjectName,
    string? TeacherName,
    int ActiveStudents,
    int Capacity,
    string Semester,
    int Status,
    int PastSessions,
    int TotalSessions);
