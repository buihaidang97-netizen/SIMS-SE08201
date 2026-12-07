namespace SIMS.Models;

/// <summary>Một lớp của giảng viên đọc từ DB (chưa tính trạng thái/tiến độ). Sessions: ngày + ca từng buổi.</summary>
public sealed record TeacherClassRow(
    int ClassId,
    string Code,
    int MajorId,
    string? MajorCode,
    string SubjectCode,
    string SubjectName,
    DateTime? StartDate,
    DateTime? EndDate,
    int StoredStatus,
    int ActiveStudents,
    IReadOnlyList<(DateTime Date, int? SlotNumber)> Sessions);
