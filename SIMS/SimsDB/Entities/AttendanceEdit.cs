namespace SIMS.SimsDB.Entities;

/// <summary>
/// Một lần giảng viên sửa phiếu điểm danh đã lưu trước đó (HIẾU). Ghi cùng giao dịch với lần lưu điểm danh;
/// Admin xem ở trang "Nhật ký sửa điểm danh". Details là JSON danh sách thay đổi từng sinh viên (cũ → mới).
/// </summary>
public class AttendanceEdit
{
    public long EditId { get; set; }
    public int ClassSessionId { get; set; }
    public int ClassId { get; set; }
    public int EditorId { get; set; }
    public DateTimeOffset EditedAt { get; set; }
    public int ChangedCount { get; set; }
    public string Details { get; set; } = "[]";
}
