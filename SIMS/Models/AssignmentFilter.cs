// khai báo namespace model
namespace SIMS.Models;

// bộ lọc danh sách bài tập
public sealed class AssignmentFilter
{
    // từ khóa tìm theo tên bài hoặc mã lớp
    public string? Search { get; set; }
    // lọc theo lớp
    public int? ClassId { get; set; }
    // lọc theo loại bài tập
    public string? Type { get; set; }
}
