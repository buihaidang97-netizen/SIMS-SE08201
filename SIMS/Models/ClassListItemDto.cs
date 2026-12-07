namespace SIMS.Models;

// Một dòng trong danh sách lớp, kèm sĩ số, tiến độ (buổi đã qua / tổng buổi) và ngày để tự tính trạng thái.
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
    string? Semester,
    int Status,
    int PastSessions,
    int TotalSessions,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int MajorId = 0,
    int SubjectId = 0);
