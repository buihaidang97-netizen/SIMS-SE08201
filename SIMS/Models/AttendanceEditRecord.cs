namespace SIMS.Models;

/// <summary>Dữ liệu ghi nhật ký khi giảng viên sửa phiếu điểm danh đã lưu trước đó.</summary>
public sealed record AttendanceEditRecord(int ClassSessionId, int ClassId, int EditorId, DateTimeOffset EditedAt,
    IReadOnlyList<AttendanceEditChange> Changes);
