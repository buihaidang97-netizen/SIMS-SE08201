// khai báo namespace model
namespace SIMS.Models;

// dữ liệu cho trang danh sách bài tập
public sealed class AssignmentIndexViewModel
{
    // bộ lọc đang chọn
    public AssignmentFilter Filter { get; init; } = new();
    // danh sách bài tập
    public IReadOnlyList<AssignmentListItemDto> Items { get; init; } = [];
    // danh sách lớp cho ô lọc lớp
    public IReadOnlyList<CourseClassOptionDto> Classes { get; init; } = [];

    // được phép tạo, sửa, chấm bài (giảng viên)
    public bool CanManage { get; init; }
}
