namespace SIMS.Models;

public sealed class AssignmentIndexViewModel
{
    public AssignmentFilter Filter { get; init; } = new();
    public IReadOnlyList<AssignmentListItemDto> Items { get; init; } = [];
    public IReadOnlyList<CourseClassOptionDto> Classes { get; init; } = [];

    /// <summary>Giảng viên được tạo/sửa/chấm; Admin chỉ xem.</summary>
    public bool CanManage { get; init; }
}
