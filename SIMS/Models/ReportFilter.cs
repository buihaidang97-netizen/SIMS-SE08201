namespace SIMS.Models;

// [BỘ LỌC BÁO CÁO] bind từ query string ở ReportController (Index và Export dùng chung -> file xuất khớp màn hình).
// ReportService.Normalize làm sạch trước khi dùng (tab theo vai trò, đảo ngày, TeacherId chỉ cho Admin).

/// <summary>Bộ lọc báo cáo (GET query). Bỏ trống = không lọc theo tiêu chí đó.</summary>
public sealed class ReportFilter
{
    // Tab: grades / attendance / courses / users.
    public string Tab { get; set; } = ReportTabs.Grades;
    // Khoảng ngày.
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int? MajorId { get; set; }
    public int? SubjectId { get; set; }
    public int? ClassId { get; set; }
    // Lọc theo giảng viên (chỉ Admin).
    public int? TeacherId { get; set; }
}
