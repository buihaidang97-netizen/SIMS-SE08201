namespace SIMS.Models;

/// <summary>Bộ lọc danh sách bài tập (GET query): tìm theo tên bài/mã lớp, lọc lớp, lọc loại bài.</summary>
public sealed class AssignmentFilter
{
    public string? Search { get; set; }
    public int? ClassId { get; set; }
    public string? Type { get; set; }
}
