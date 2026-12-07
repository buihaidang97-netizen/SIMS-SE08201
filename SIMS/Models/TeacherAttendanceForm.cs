namespace SIMS.Models;

/// <summary>Dữ liệu form "Lưu điểm danh" (gửi 1 lần cả phiếu).</summary>
public sealed class TeacherAttendanceForm
{
    public int ClassId { get; set; }
    public int SessionId { get; set; }
    public List<TeacherAttendanceRowInput> Students { get; set; } = [];
}
