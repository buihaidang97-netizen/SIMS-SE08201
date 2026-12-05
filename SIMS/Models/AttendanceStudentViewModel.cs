namespace SIMS.Models;

public class AttendanceStudentViewModel
{
    public int StudentId { get; set; }
    public string? StudentCode { get; set; }
    public string FullName { get; set; } = "";

    // Null biểu diễn chưa điểm danh, không tự gán Có mặt hoặc Vắng.
    public string? Status { get; set; }
    public string? Note { get; set; }
}
