namespace SIMS.Models;

/// <summary>Bộ lọc báo cáo (GET query). Bỏ trống = không lọc theo tiêu chí đó.</summary>
public sealed class ReportFilter
{
    public string Tab { get; set; } = ReportTabs.Grades;
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int? MajorId { get; set; }
    public int? SubjectId { get; set; }
    public int? ClassId { get; set; }
    public int? TeacherId { get; set; }
}
