namespace SIMS.Models;

// Một dòng trong form điểm danh: trạng thái P (Có mặt) / L (Muộn) / A (Vắng) và ghi chú.
public sealed class TeacherAttendanceRowInput
{
    public int StudentId { get; set; }
    public string? Status { get; set; }
    public string? Note { get; set; }
}
