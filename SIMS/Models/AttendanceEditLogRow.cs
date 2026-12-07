namespace SIMS.Models;

/// <summary>Một dòng trên trang Admin "Nhật ký sửa điểm danh".</summary>
public sealed record AttendanceEditLogRow(long EditId, DateTimeOffset EditedAt, string EditorName, string EditorEmail,
    int ClassId, string ClassCode, string SubjectName, DateTime SessionDate, int? SlotNumber, TimeOnly? StartTime,
    int ChangedCount, IReadOnlyList<AttendanceEditChange> Changes);
