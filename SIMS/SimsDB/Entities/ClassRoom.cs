namespace SIMS.SimsDB.Entities;

public class ClassRoom
{
    public int ClassId { get; set; }
    public int SubjectId { get; set; }
    public int? TeacherId { get; set; }
    public string Code { get; set; } = "";
    public int Capacity { get; set; }
    // Không bắt buộc: mở lớp để trống, có thể nhập sau ở trang Sửa.
    public string? Semester { get; set; }
    public int? MajorId { get; set; }
    public string? Name { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public int TotalSessions { get; set; }

    // 0: Chưa mở, 1: Đang học, 2: Đã đóng (theo classes.status của LMS)
    public int Status { get; set; }
}
